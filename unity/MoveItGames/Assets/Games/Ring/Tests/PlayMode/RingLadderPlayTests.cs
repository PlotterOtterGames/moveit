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

namespace MoveIt.Games.Ring.Tests
{
    /// <summary>The full game round the bout (2026-12-25): the way up the ladder, and two scripted people (fake_sender --script box_duo, one
    /// person a packet as on the box) who raise their hands and box each other through the camera.</summary>
    public class RingLadderPlayTests
    {
        const int MotionPort = 5047;

        Process _sender;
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
            RingGame.Saving = RingGame.Intro = true;
            foreach (var p in _game.Players) p.Held = null;
            if (_sender != null && !_sender.HasExited) _sender.Kill();
            _sender?.Dispose();
            _sender = null;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            yield return null;
        }

        /// <summary>The bout ends with this one knocked out, whatever it takes.</summary>
        IEnumerator KnockOut(int loser)
        {
            var f = _game.Fight;
            float until = Time.realtimeSinceStartup + 25f;
            while (f.Phase != FightPhase.Over && Time.realtimeSinceStartup < until)
            {
                var o = f.Fighters[loser];
                Time.timeScale = f.Phase == FightPhase.Boxing ? 1f : 6f;
                if (o.State == FighterState.Boxing) { o.Health = Mathf.Min(o.Health, 0.01f); o.Stagger = 1f; o.Knockdowns = 4; }
                f.Punch(1 - loser, 1, new PunchShape { Kind = PunchKind.Uppercut }, 1f);
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.AreEqual(FightPhase.Over, f.Phase);
            Assert.AreEqual(1 - loser, f.Winner);
            while (_game.Now != RingGame.Shot.After) yield return null;
            yield return new WaitForSeconds(1.6f);
        }

        IEnumerator Next()
        {
            var before = _game.Fight;
            var goOn = typeof(RingGame).GetMethod("GoOn", BindingFlags.NonPublic | BindingFlags.Instance);
            goOn.Invoke(_game, null);
            yield return null;
            Assert.IsTrue(_game.Fight != before || _game.Now == RingGame.Shot.Title);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheLadder_AWinBringsTheNext_TheBossABelt_TheLastOneTheEnd()
        {
            var up = FighterInput.Guard(new Vector3(0.19f, 0.06f, 0.26f));
            _game.Players[0].Held = up;
            for (int i = 0; i < 2; i++) _game.Progress.Took(i, RingProgress.Won);
            _game.NewFight(2);
            _game.Cpu.Style.Still = true;
            while (_game.Now != RingGame.Shot.Bout) yield return null;
            yield return KnockOut(1);
            yield return RingPicturesTests.Shot("after_won");
            Assert.AreEqual(3, _game.Progress.StarsOf(2), "won, by a knockout, never down");
            Assert.IsTrue(_game.Progress.Open(3));

            // the boss of the first place: a belt, then the next place
            yield return Next();
            Assert.AreEqual(3, _game.Opponent);
            Assert.AreEqual(0, _game.Arena.Now);
            _game.Cpu.Style.Still = true;
            while (_game.Now != RingGame.Shot.Bout) yield return null;
            yield return KnockOut(1);
            yield return new WaitForSeconds(2.2f);
            yield return RingPicturesTests.Shot("after_belt");
            Assert.IsTrue(_game.Progress.Belt(0));
            yield return Next();
            Assert.AreEqual(4, _game.Opponent);
            Assert.AreEqual(1, _game.Arena.Now, "by the sea");

            // lost: the same one again, a little easier
            _game.Cpu.Style.Still = true;
            float tough = _game.Fight.Fighters[1].Tough, wanted = _game.Cpu.Style.Tough;
            while (_game.Now != RingGame.Shot.Bout) yield return null;
            yield return KnockOut(0);
            yield return RingPicturesTests.Shot("after_lost");
            yield return Next();
            Assert.AreEqual(4, _game.Opponent);
            Assert.Less(_game.Cpu.Style.Tough, wanted);

            // the last one: the end of the ladder is the ladder
            for (int i = 4; i < 11; i++) _game.Progress.Took(i, 7);
            _game.NewFight(11);
            Assert.AreEqual(2, _game.Arena.Now);
            _game.Cpu.Style.Still = true;
            while (_game.Now != RingGame.Shot.Bout) yield return null;
            yield return KnockOut(1);
            yield return RingPicturesTests.Shot("after_king");
            Assert.IsTrue(_game.Progress.Done);
            yield return Next();
            Assert.AreEqual(RingGame.Shot.Title, _game.Now);
            yield return new WaitForSeconds(0.9f);
            yield return RingPicturesTests.Shot("title_done");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TwoPeople_RaiseTheirHands_AndEachBoxesWithTheirOwn()
        {
            _game.Title(2);
            StartFakePlayer("box_duo", "--alternate");
            float until = Time.realtimeSinceStartup + 25f;
            while (_game.Now == RingGame.Shot.Title && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(RingGame.Shot.Versus, _game.Now, "both hands of both people up: it begins");
            while (_game.Now != RingGame.Shot.Bout && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(2, _game.People);
            var f = _game.Fight;
            var thrown = new int[2];
            var blocked = new int[2];
            var landed = new int[2];
            var guards = new float[2];
            float waited = 0f, from = Time.realtimeSinceStartup;
            f.OnEvent += e =>
            {
                if (e.Kind == FightEventKind.Thrown) thrown[e.Fighter]++;
                if (e.Kind == FightEventKind.Blocked) blocked[e.Fighter]++;
                if (e.Kind == FightEventKind.Landed) landed[e.Fighter]++;
            };
            bool shot = false;
            while (Time.realtimeSinceStartup < from + 32f)
            {
                for (int i = 0; i < 2; i++)
                {
                    var m = f.Fighters[i];
                    m.Health = Mathf.Max(m.Health, 0.5f);  // (nobody goes down: their hands are what counts here)
                    m.Stagger = Mathf.Min(m.Stagger, 0.4f);
                    if (!RingRules.IsLow(m.Input.LeftHeld) && !RingRules.IsLow(m.Input.RightHeld)) guards[i] += Time.deltaTime;
                }
                if (_game.Waiting) waited += Time.unscaledDeltaTime;
                if (!shot && f.Fighters[0].Right.Coming && landed[0] > 1) { shot = true; yield return RingPicturesTests.Shot("bout_two_camera"); }
                yield return null;
            }
            Debug.Log($"[RingTest] two people by camera: {_game.Players[0].Source} {_game.Players[1].Source}, thrown {thrown[0]} {thrown[1]}, landed {landed[0]} {landed[1]}, " +
                      $"stopped {blocked[0]} {blocked[1]}, guarding {guards[0]:0.0} s {guards[1]:0.0} s, waited {waited:0.0} s");
            Assert.AreEqual("camera", _game.Players[0].Source);
            Assert.AreEqual("camera", _game.Players[1].Source);
            for (int i = 0; i < 2; i++)
            {
                Assert.GreaterOrEqual(thrown[i], 10, $"player {i + 1}'s punches are read");
                Assert.Greater(landed[i] + blocked[i], 3);
                Assert.Greater(guards[i], 3f, $"player {i + 1}'s guard");
            }
            Assert.Less(waited, 0.5f, "both are there all along");

            // one leaves: it waits for them
            _sender.Kill();
            yield return new WaitForSeconds(1.8f);
            Assert.IsTrue(_game.Waiting);
            yield return RingPicturesTests.Shot("bout_two_away");
        }

        void StartFakePlayer(string script, string more = "")
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../motion-service-py"));
            string python = Path.Combine(dir, ".venv/Scripts/python.exe");
            if (!File.Exists(python)) python = @"D:\Projects\moveit\motion-service-py\.venv\Scripts\python.exe";  // (a worktree has no environment of its own)
            _sender = Process.Start(new ProcessStartInfo(python, $"\"{Path.Combine(dir, "fake_sender.py")}\" --script {script} --port {MotionPort} {more}")
            { WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true });
        }
    }
}
