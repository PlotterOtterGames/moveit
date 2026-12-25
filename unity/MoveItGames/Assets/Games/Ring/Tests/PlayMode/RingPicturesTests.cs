using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MoveIt.Games.Ring.Tests
{
    /// <summary>Every screen of Boks!, photographed at the TV's size (unity/captures/boks/*.png): look at them after any change to its looks.</summary>
    public class RingPicturesTests
    {
        RingGame _game;
        float _volume;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _volume = AudioListener.volume;
            AudioListener.volume = 0f;
            RingGame.Saving = RingGame.Autoplay = false;
            RingGame.StartOpponent = -1;
            RingGame.Intro = true;
            SceneManager.LoadScene("Ring");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<RingGame>();
            Assert.IsNotNull(_game, "Ring scene has no RingGame");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            AudioListener.volume = _volume;
            RingGame.Saving = RingGame.Intro = true;
            RingGame.Autoplay = false;
            foreach (var p in _game.Players) p.Held = null;
            if (MoveIt.Motion.MotionSystem.Instance != null) Object.Destroy(MoveIt.Motion.MotionSystem.Instance.gameObject);
            yield return null;
        }

        static readonly FighterInput Up = FighterInput.Guard(new Vector3(0.19f, 0.06f, 0.26f));

        [UnityTest, Timeout(120000)]
        public IEnumerator One_TheTitle_TheLadder_EachPlace()
        {
            foreach (int won in new[] { 0, 5, 11 })
            {
                for (int i = 0; i < won; i++) _game.Progress.Took(i, i % 3 == 0 ? 7 : i % 3 == 1 ? 3 : 1);
                _game.Title(1);
                yield return new WaitForSeconds(0.9f);
                Assert.AreEqual(RingGame.Shot.Title, _game.Now);
                Assert.AreEqual(won, _game.Opponent, "whoever comes next is picked");
                yield return Shot($"title{won}");
            }
            _game.Players[0].Held = Up;
            foreach (int foe in new[] { 0, 5, 11 })
            {
                _game.NewFight(foe);
                _game.Cpu.Style.Still = true;
                yield return new WaitForSeconds(1.5f);
                yield return Shot($"versus{foe}");
                while (_game.Now != RingGame.Shot.Bout) yield return null;
                yield return new WaitForSeconds(0.3f);
                yield return Shot($"bell{foe}");
                yield return new WaitForSeconds(1.4f);
                yield return Shot($"bout{foe}");
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Two_TheTitle_TheSplitScreen_TheWinner()
        {
            _game.Title(2);
            yield return new WaitForSeconds(0.9f);
            yield return Shot("title_two");
            foreach (var p in _game.Players) p.Held = Up;
            _game.NewMatch();
            yield return new WaitForSeconds(1.4f);
            yield return Shot("versus_two");
            while (_game.Now != RingGame.Shot.Bout) yield return null;
            yield return new WaitForSeconds(1.6f);
            yield return Shot("bout_two");
            var f = _game.Fight;
            Assert.IsTrue(f.People);
            f.Punch(1, 1, new PunchShape { Kind = PunchKind.Uppercut }, 1f);
            yield return new WaitForSeconds(0.24f);
            yield return Shot("bout_two_hit");
            yield return new WaitForSeconds(0.8f);
            f.Fighters[0].Health = 0.02f;
            f.Fighters[0].Stagger = 1f;
            f.Fighters[0].Knockdowns = 4;
            f.Punch(1, 1, new PunchShape { Kind = PunchKind.Uppercut }, 1f);
            yield return new WaitForSeconds(1.6f);
            yield return Shot("bout_two_down");
            Time.timeScale = 6f;
            float until = Time.realtimeSinceStartup + 15f;
            while (f.Phase != FightPhase.Over && Time.realtimeSinceStartup < until) yield return null;
            Time.timeScale = 1f;
            while (_game.Now != RingGame.Shot.After) yield return null;
            Assert.AreEqual(1, f.Winner);
            yield return new WaitForSeconds(2.6f);
            yield return Shot("after_two");
            Assert.AreEqual(1, _game.Series.Won[1]);
        }

        public static IEnumerator Shot(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures/boks/shots"));
            Directory.CreateDirectory(dir);
            yield return new WaitForEndOfFrame();
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
            yield return null;
        }
    }
}
