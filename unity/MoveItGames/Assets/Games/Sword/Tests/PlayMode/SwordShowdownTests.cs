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

namespace MoveIt.Games.Sword.Tests
{
    /// <summary>
    /// Shpata!'s Showdown in its scene (2026-12-08): chosen on the map, started by the scripted duellist's raised hands
    /// (fake_sender --script sword: slashes both ways, chops, two-handed chops, both shields, leans, a jump, a duck, both arms
    /// up) whose cuts knock the lake's enemies into the water through the camera pipeline while its shields meet theirs; and
    /// a stage played by the game itself from its first wave to the champion and the results. Screenshots showdown_*.png in
    /// unity/captures.
    /// </summary>
    public class SwordShowdownTests
    {
        const int MotionPort = 5013;

        Process _sender;
        SwordGame _game;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            SwordGame.Saving = false;
            PlayerPrefs.DeleteKey("sword.progress");
            PlayerPrefs.DeleteKey("sword.showdown");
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

        [UnityTest, Timeout(300000)]
        public IEnumerator FromTheMap_TheScriptedDuellist_CutsThemIntoTheWater_ThroughTheCamera()
        {
            int swung = 0, landed = 0, bounced = 0, down = 0, attacks = 0, blocked = 0, dodged = 0, hit = 0, arrived = 0;
            _game.ShowdownEvents += e =>
            {
                switch (e.Kind)
                {
                    case ShowdownEventKind.Swung: swung++; break;
                    case ShowdownEventKind.Cut:
                        if (e.Outcome is Outcome.Hit or Outcome.Interrupted or Outcome.Broken) landed++;
                        else if (e.Outcome == Outcome.Blocked) bounced++;
                        break;
                    case ShowdownEventKind.KnockedOut: down++; break;
                    case ShowdownEventKind.Arrive: arrived++; break;
                    case ShowdownEventKind.Attacked:
                        attacks++;
                        if (e.Outcome == Outcome.Blocked) blocked++;
                        else if (e.Outcome == Outcome.Dodged) dodged++;
                        else if (e.Outcome == Outcome.Hit) hit++;
                        break;
                }
            };
            yield return new WaitForSeconds(1.0f);
            _game.ChooseShowdown(SwordDifficulty.Easy, 0);
            yield return new WaitForSeconds(0.8f);
            yield return Screenshot("showdown_map.png");
            StartFakePlayer("sword");
            yield return WaitFor(() => MotionSystem.Instance.ActiveBody != null && MotionSystem.Instance.ActiveBody.IsTracking, 8f);
            Assert.IsNotNull(MotionSystem.Instance.ActiveBody, "the scripted duellist is seen");
            // both hands up on the map start Showdown (the map's game row says so)
            yield return WaitFor(() => _game.Current != SwordGame.Phase.Waiting, 12f);
            Assert.AreEqual(SwordGame.Phase.Showdown, _game.Current, "both hands up start the chosen game: Showdown");
            yield return new WaitForSeconds(1.0f);
            yield return Screenshot("showdown_intro.png");
            bool tell = false, cut = false, wave = false, balloons = false, armsUp = false, front = false, high = false;
            float deadline = Time.realtimeSinceStartup + 85f;
            while (Time.realtimeSinceStartup < deadline && _game.Current == SwordGame.Phase.Showdown && !_game.ShowdownResults)
            {
                var s = _game.CurrentShowdown;
                high |= s.LastPose.Shield == Guard.High;
                front |= s.LastPose.Shield == Guard.Front;
                armsUp |= s.LastPose.ArmsUp;
                var e = s.Engaged;
                if (!wave && e != null && e.Place == EnemyPlace.Engaged && s.Enemies.Count >= 3)
                {
                    wave = true;
                    yield return Screenshot("showdown_wave.png");
                }
                if (!tell && e != null && e.Act == Act.WindUp && e.ActTime > e.ActLength * 0.6f)
                {
                    tell = true;
                    yield return Screenshot("showdown_tell.png");
                }
                if (!cut && down > 0 && s.Enemies.Exists(x => x.Place == EnemyPlace.Falling && x.PlaceTime > 0.25f && x.PlaceTime < 0.4f))
                {
                    cut = true;
                    yield return Screenshot("showdown_cut.png");
                }
                if (!balloons && s.Phase == ShowdownPhase.Breather && s.Balloons.Exists(b => !b.Popped && b.Height > 1f))
                {
                    balloons = true;
                    yield return Screenshot("showdown_balloons.png");
                }
                yield return null;
            }
            var sd = _game.CurrentShowdown;
            Log($"the scripted duellist: swung {swung}, landed {landed}, bounced {bounced}, down {down} of {arrived} arrived, wave {sd.Wave + 1}; " +
                $"their cuts {attacks}: blocked {blocked}, dodged {dodged}, hit {hit}; hearts {sd.Hearts}, best combo {sd.BestCombo}, " +
                $"shields seen high {high} front {front}, arms up {armsUp}, balloons popped {sd.BalloonsPopped}");
            Assert.GreaterOrEqual(swung, 10, "the camera's cuts reach the rules");
            Assert.GreaterOrEqual(down, 5, "and knock the enemies into the water");
            Assert.GreaterOrEqual(sd.Wave, 1, "the first wave cut down");
            Assert.That(high && front, "both shields seen");
            Assert.Greater(attacks, 0, "the enemies swing too");
        }

        [UnityTest, Timeout(360000)]
        public IEnumerator TheGamePlayingItself_ClearsTheLake_TheChampion_TheResults()
        {
            int bossIn = 0;
            _game.ShowdownEvents += e => { if (e.Kind == ShowdownEventKind.BossIn) bossIn++; };
            yield return new WaitForSeconds(1.0f);
            _game.Autoplay = true;
            _game.ChooseShowdown(SwordDifficulty.Easy, 0);
            _game.BeginShowdown();
            Assert.AreEqual(SwordGame.Phase.Showdown, _game.Current);
            bool boss = false, super = false, bossTell = false;
            float deadline = Time.realtimeSinceStartup + 240f;
            while (Time.realtimeSinceStartup < deadline && !_game.ShowdownResults)
            {
                var s = _game.CurrentShowdown;
                if (!boss && s.Phase == ShowdownPhase.BossIn && s.PhaseTime > 1.2f)
                {
                    boss = true;
                    yield return Screenshot("showdown_boss.png");
                }
                if (!super && s.HeroAct == Act.Super && s.HeroActTime > Showdown.SuperRise * 0.8f)
                {
                    super = true;
                    yield return Screenshot("showdown_super.png");
                }
                if (!bossTell && s.Engaged != null && s.Engaged.Boss && s.Engaged.Act == Act.WindUp && s.Engaged.ActTime > s.Engaged.ActLength * 0.6f)
                {
                    bossTell = true;
                    yield return Screenshot("showdown_boss_tell.png");
                }
                yield return null;
            }
            Assert.IsTrue(_game.ShowdownResults, "the stage played to its end");
            var sd = _game.CurrentShowdown;
            Log($"the game by itself: {(sd.Won ? "cleared" : "lost")} in {sd.Time:0} s, stars {sd.Stars}, down {sd.KnockedOut}, hearts lost {sd.HeartsLost}, " +
                $"best combo {sd.BestCombo}, supers {sd.Supers}, balloons {sd.BalloonsPopped}");
            Assert.IsTrue(sd.Won, "the hero defending each tell and cutting where the shields aren't clears the lake");
            Assert.AreEqual(1, bossIn, "the champion came at the end");
            Assert.IsTrue(sd.BossEnemy.Down, "and went into the water");
            yield return new WaitForSeconds(1.5f);
            yield return Screenshot("showdown_results.png");
            yield return new WaitForSeconds(2.5f);
            yield return Screenshot("showdown_results_next.png");
        }

        static IEnumerator WaitFor(System.Func<bool> done, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < deadline && !done()) yield return null;
        }

        static void Log(string text) => Debug.Log($"[ShowdownTest] {text}");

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
