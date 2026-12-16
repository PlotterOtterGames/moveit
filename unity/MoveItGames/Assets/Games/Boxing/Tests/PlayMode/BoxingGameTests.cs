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
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace MoveIt.Games.Boxing.Tests
{
    /// <summary>
    /// Superboks! in its scene: the climb's map and every stage (its intro, its fight from behind the see-through hero;
    /// screenshots boxing_*.png in unity/captures), a fight played by the scripted boxer (fake_sender --script box: punches
    /// of every kind, a held guard, dodges by stepping aside, a duck, a flurry, both arms up) through the camera pipeline,
    /// and a won fight: the knockdown's shot, the referee's count, the knockout from the side and the front, the results.
    /// </summary>
    public class BoxingGameTests
    {
        const int MotionPort = 5031;

        Process _sender;
        BoxingGame _game;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            BoxingGame.Saving = false;
            PlayerPrefs.DeleteKey("boxing.progress");
            SceneManager.LoadScene("Boxing");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<BoxingGame>();
            Assert.IsNotNull(_game, "Boxing scene has no BoxingGame");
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
            BoxingGame.Saving = true;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            yield return null;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheMap_AndEveryStage_FromTheMapAndFromTheFight()
        {
            yield return new WaitForSeconds(1.2f);
            yield return Screenshot("boxing_map.png");
            _game.OpenAll(BoxingDifficulty.Easy);
            for (int stage = 0; stage < Campaign.Stages.Length; stage++)
            {
                int fight = stage * Campaign.FightsPerStage + Campaign.FightsPerStage - 1;
                _game.Choose(BoxingDifficulty.Easy, fight);
                yield return new WaitForSeconds(0.8f);
                yield return Screenshot($"boxing_stage{stage}_map.png");
                _game.BeginIntro();
                yield return new WaitForSeconds(0.7f);
                yield return Screenshot($"boxing_stage{stage}_intro.png");
                yield return new WaitForSeconds(1.5f);
                if (stage == 0) yield return Screenshot("boxing_intro_vs.png");
                float deadline = Time.realtimeSinceStartup + 8f;
                while (Time.realtimeSinceStartup < deadline && _game.Current != BoxingGame.Phase.Fight) yield return null;
                Assert.AreEqual(BoxingGame.Phase.Fight, _game.Current, "the fight starts after the intro");
                yield return new WaitForSeconds(2.6f);
                yield return Screenshot($"boxing_stage{stage}_fight.png");
                Log($"stage {stage}: {Campaign.Opponent(fight).Id} ({_game.Bout.Opponent.Name}), the opponent {_game.Bout.State}");
                // back to the map for the next stage
                typeof(BoxingGame).GetMethod("SetPhase", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(_game, new object[] { BoxingGame.Phase.Waiting });
            }
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheScriptedBoxer_Punches_Guards_Dodges_Ducks_ThroughTheCamera()
        {
            int landed = 0, blocked = 0, thrown = 0, impacts = 0;
            var kinds = new HashSet<Blow>();
            bool body = false, guardSeen = false, leanLeft = false, leanRight = false, duckSeen = false, armsUp = false, hintShot = false;
            _game.BoutEvents += e =>
            {
                if (e.Kind == BoutEventKind.Thrown)
                {
                    thrown++;
                    kinds.Add(e.Blow);
                    body |= e.Body;
                }
                if (e.Kind == BoutEventKind.Landed && e.Outcome is Outcome.Hit or Outcome.Interrupted) landed++;
                if (e.Kind == BoutEventKind.Landed && e.Outcome == Outcome.Blocked) blocked++;
                if (e.Kind == BoutEventKind.Impact) impacts++;
            };
            StartFakePlayer("box");
            float deadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < deadline && (MotionSystem.Instance.ActiveBody == null || !MotionSystem.Instance.ActiveBody.IsTracking)) yield return null;
            Assert.IsNotNull(MotionSystem.Instance.ActiveBody, "the scripted boxer is seen");
            // both hands up on the map start the fight (the first one, easy)
            deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline && _game.Current == BoxingGame.Phase.Waiting) yield return null;
            if (_game.Current == BoxingGame.Phase.Waiting) _game.BeginIntro();
            deadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < deadline && _game.Current != BoxingGame.Phase.Fight) yield return null;
            Assert.AreEqual(BoxingGame.Phase.Fight, _game.Current);
            bool shotFight = false, shotHit = false, shotGuard = false, shotLean = false, shotDuck = false, shotLow = false;
            bool lowLeft = false, lowRight = false;
            int lowDrawn = 0, lowDrawnRight = 0;
            float lowHeld = 0f;
            int lastLanded = 0;
            deadline = Time.realtimeSinceStartup + 75f;
            while (Time.realtimeSinceStartup < deadline && _game.Current == BoxingGame.Phase.Fight)
            {
                var b = _game.Bout;
                var pose = b.LastPose;
                guardSeen |= pose.Guard;
                // each glove its own: the body's left guarded with the right side's face open, and the other way round
                bool nowLowLeft = pose.Guards(true, -1) && !pose.Guards(true, 1) && pose.Guards(false, 1);
                bool nowLowRight = pose.Guards(true, 1) && !pose.Guards(true, -1) && pose.Guards(false, -1);
                lowLeft |= nowLowLeft;
                lowRight |= nowLowRight;
                // the hero's gloves follow: the low one drawn lower than the raised one (once the guard has been held a
                // quarter second: the drawn glove follows the hand on the camera's clock, a little behind)
                lowHeld = nowLowLeft || nowLowRight ? lowHeld + Time.deltaTime : 0f;
                if (lowHeld > 0.25f)
                {
                    float dy = _game.HeroGlove(nowLowLeft ? 1 : -1).y - _game.HeroGlove(nowLowLeft ? -1 : 1).y;
                    lowDrawn++;
                    if (dy > 0.08f) lowDrawnRight++;
                }
                if (!shotLow && (lowLeft || lowRight) && b.Phase == BoutPhase.Fighting)
                {
                    shotLow = true;
                    yield return Screenshot("boxing_glove_low.png");
                }
                leanLeft |= pose.Lean < 0;
                leanRight |= pose.Lean > 0;
                duckSeen |= pose.Duck;
                armsUp |= pose.ArmsUp;
                if (!shotFight && b.Phase == BoutPhase.Fighting && b.Time > 4.0)
                {
                    shotFight = true;
                    yield return Screenshot("boxing_fight.png");
                }
                // its punch coming at the camera (no prompt: its body shows it)
                if (!hintShot && b.State == Foe.Strike && b.StateTime > b.StateLength * 0.5f)
                {
                    hintShot = true;
                    yield return Screenshot("boxing_incoming.png");
                }
                if (!shotHit && landed > lastLanded && landed >= 3)
                {
                    shotHit = true;
                    yield return Screenshot("boxing_hit.png");
                }
                lastLanded = landed;
                if (!shotGuard && pose.Guard && b.Phase == BoutPhase.Fighting)
                {
                    shotGuard = true;
                    yield return Screenshot("boxing_guard.png");
                }
                if (!shotLean && pose.Lean != 0 && b.Phase == BoutPhase.Fighting)
                {
                    shotLean = true;
                    yield return Screenshot("boxing_lean.png");
                }
                if (!shotDuck && pose.Duck && b.Phase == BoutPhase.Fighting)
                {
                    shotDuck = true;
                    yield return Screenshot("boxing_duck.png");
                }
                if (b.Phase == BoutPhase.Down)
                {
                    yield return Screenshot(b.DownFighter == 0 ? "boxing_down_hero.png" : "boxing_down_foe.png");
                    while (_game.Current == BoxingGame.Phase.Fight && _game.Bout.Phase == BoutPhase.Down) yield return null;
                }
                yield return null;
            }
            Log($"thrown {thrown} (kinds {string.Join(", ", kinds)}, body {body}), landed {landed}, blocked {blocked}, their punches {impacts}; " +
                $"guard {guardSeen}, a glove low left {lowLeft}, right {lowRight}, lean left {leanLeft}, right {leanRight}, duck {duckSeen}, arms up {armsUp}; " +
                $"moves: glitches {_game.Moves.GlitchesIgnored}, raises {_game.Moves.RaisesIgnored}");
            Assert.GreaterOrEqual(thrown, 15, "the scripted punches reach the fight");
            Assert.GreaterOrEqual(landed, 5, "and land");
            Assert.That(kinds.Contains(Blow.Straight), "jabs");
            Assert.That(kinds.Contains(Blow.Uppercut) || kinds.Contains(Blow.Hook), "an uppercut or a hook");
            Assert.That(guardSeen, "the guard is seen");
            Assert.That(lowLeft && lowRight, "each glove on its own: one low over the belly, the other up");
            Log($"the hero's gloves drawn with the low one lower: {lowDrawnRight} of {lowDrawn} frames");
            Assert.Greater(lowDrawnRight, lowDrawn * 0.8f, "the hero's gloves are drawn where the hands are");
            Assert.That(leanLeft && leanRight, "dodges both ways");
            Assert.That(duckSeen, "the duck");
            Assert.That(armsUp, "both arms up");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AWonFight_ShowsTheResults_AndOpensTheNext()
        {
            yield return new WaitForSeconds(0.8f);
            _game.Choose(BoxingDifficulty.Easy, 0);
            _game.BeginIntro();
            float deadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < deadline && _game.Current != BoxingGame.Phase.Fight) yield return null;
            Assert.AreEqual(BoxingGame.Phase.Fight, _game.Current);
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && _game.Bout.Phase != BoutPhase.Fighting) yield return null;
            // knock it down until it stays down: punches from the keys (no camera here)
            for (int down = 0; down < 6 && _game.Bout.Phase != BoutPhase.Over; down++)
            {
                while (_game.Bout.Phase is BoutPhase.Down or BoutPhase.Starting or BoutPhase.Rest) yield return null;
                if (_game.Bout.Phase == BoutPhase.Over) break;
                _game.Bout.SetHealth(1f);
                _game.Bout.HoldGuard(Guard.Open, 2f);
                _game.Bout.Punch(_game.Bout.Time, true, Blow.Uppercut, false, 5f);
                yield return new WaitForSeconds(0.4f);
                if (down == 0) yield return Screenshot("boxing_knockdown.png");
                if (down == 0)
                {
                    yield return new WaitForSeconds(2.2f);
                    yield return Screenshot("boxing_count.png");
                }
                deadline = Time.realtimeSinceStartup + 14f;
                while (Time.realtimeSinceStartup < deadline && _game.Bout.Phase == BoutPhase.Down) yield return null;
            }
            Assert.AreEqual(BoutPhase.Over, _game.Bout.Phase);
            Assert.IsTrue(_game.Bout.HeroWon);
            yield return new WaitForSeconds(0.6f);
            yield return Screenshot("boxing_ko_side.png");
            yield return new WaitForSeconds(2.0f);
            yield return Screenshot("boxing_ko_front.png");
            deadline = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < deadline && _game.Current != BoxingGame.Phase.Result) yield return null;
            Assert.AreEqual(BoxingGame.Phase.Result, _game.Current);
            yield return new WaitForSeconds(2.6f);
            yield return Screenshot("boxing_results.png");
            Assert.IsTrue(_game.Progress.Won(BoxingDifficulty.Easy, 0));
            Assert.IsTrue(_game.Progress.Unlocked(BoxingDifficulty.Easy, 1));
            Assert.AreEqual(1, _game.SelectedFight, "the map moved on to the next fight");
        }

        /// <summary>The trainings (2026-12-07): the map with each drill chosen, then each drill played by the game itself
        /// (dodging: the balls dodged; the mitts: punched with their hand and punch; the sandbag: pounded until it flies
        /// off), each to its results with a medal and a best. Screenshots training_*.png.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator Training_TheThreeDrills_FromTheMap_ToTheirResults()
        {
            yield return new WaitForSeconds(1f);
            for (int k = 0; k < BoxingProgress.DrillCount; k++)
            {
                _game.ChooseMode(k);
                yield return new WaitForSeconds(0.8f);
                yield return Screenshot($"training_map_{k}.png");
            }
            _game.Autoplay = true;
            // dodging
            int dodged = 0, released = 0;
            _game.DrillEvents += e =>
            {
                if (e.Kind == DrillEventKind.Dodged) dodged++;
                if (e.Kind == DrillEventKind.Release) released++;
            };
            _game.BeginDrill(DrillKind.Dodge);
            yield return new WaitForSeconds(0.6f);
            yield return Screenshot("training_dodge_ready.png");
            var dodge = (DodgeDrill)_game.Drill;
            float deadline = Time.realtimeSinceStartup + 12f;
            while (Time.realtimeSinceStartup < deadline && !dodge.Balls.Any(b => b.State == BallState.Flying && dodge.Time - b.ReleaseAt > 0.25)) yield return null;
            yield return Screenshot("training_dodge_throw.png");
            deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline && dodged < 2) yield return null;
            yield return new WaitForSeconds(0.1f);
            yield return Screenshot("training_dodge.png");
            yield return new WaitForSeconds(6f);
            dodge.EndIn(0.2f);
            deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline && !_game.DrillResults) yield return null;
            Assert.IsTrue(_game.DrillResults, "dodging ends in its results");
            yield return new WaitForSeconds(2.7f);
            yield return Screenshot("training_dodge_results.png");
            Log($"dodging: {released} balls, dodged {dodge.Dodges}, hit {dodge.Hits}, level {dodge.Level + 1}, score {dodge.Score}, medal {dodge.Medal}");
            Assert.GreaterOrEqual(dodge.Dodges, 3, "the game dodging by itself dodges");
            Assert.AreEqual(dodge.Score, _game.Progress.DrillBest[(int)DrillKind.Dodge], "its best kept");
            // the mitts
            _game.BeginDrill(DrillKind.Mitts);
            var mitts = (MittsDrill)_game.Drill;
            deadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < deadline && (mitts.Current == null || mitts.Time - mitts.Current.ShownAt < 0.3)) yield return null;
            yield return Screenshot("training_mitts.png");
            deadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < deadline && mitts.Perfects < 2) yield return null;
            yield return Screenshot("training_mitts_hit.png");
            deadline = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < deadline && !(mitts.Current != null && mitts.Current.Mitts.Any(m => !m.Open) && !mitts.Current.Resolved)) yield return null;
            yield return Screenshot("training_mitts_closed.png");
            yield return new WaitForSeconds(8f);
            mitts.EndIn(0.2f);
            deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline && !_game.DrillResults) yield return null;
            yield return new WaitForSeconds(2.7f);
            yield return Screenshot("training_mitts_results.png");
            Log($"mitts: {mitts.Calls} calls, perfect {mitts.Perfects}, good {mitts.Goods}, no {mitts.Nos}, missed {mitts.Misses}, score {mitts.Score}");
            Assert.GreaterOrEqual(mitts.Perfects, 5, "the mitts punched with their hand and punch");
            Assert.AreEqual(0, mitts.Nos, "never the closed one");
            // the sandbag
            _game.BeginDrill(DrillKind.Bag);
            var bag = (BagDrill)_game.Drill;
            yield return new WaitForSeconds(Drill.StartSeconds + 3f);
            yield return Screenshot("training_bag.png");
            bag.EndIn(1.5f);
            deadline = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < deadline && !bag.TimeIsUp) yield return null;
            yield return new WaitForSeconds(0.5f);
            yield return Screenshot("training_bag_fly.png");
            deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline && !_game.DrillResults) yield return null;
            yield return new WaitForSeconds(2.7f);
            yield return Screenshot("training_bag_results.png");
            Log($"sandbag: {bag.Punches} punches, score {bag.Score}, hardest {bag.Hardest}, best combo {bag.BestCombo}");
            Assert.GreaterOrEqual(bag.Punches, 8, "the bag pounded");
            Assert.AreEqual(bag.Score, _game.Progress.DrillBest[(int)DrillKind.Bag]);
            Assert.AreEqual((int)DrillKind.Bag, _game.Progress.Mode, "the map remembers the drill");
        }

        /// <summary>The sandbag through the camera: the scripted boxer's punches (fake_sender --script box) land on it.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Training_TheSandbag_TheScriptedBoxersPunchesThroughTheCamera()
        {
            StartFakePlayer("box");
            float deadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < deadline && (MotionSystem.Instance.ActiveBody == null || !MotionSystem.Instance.ActiveBody.IsTracking)) yield return null;
            Assert.IsNotNull(MotionSystem.Instance.ActiveBody, "the scripted boxer is seen");
            yield return new WaitForSeconds(1f);
            _game.BeginDrill(DrillKind.Bag);
            var bag = (BagDrill)_game.Drill;
            int hits = 0;
            _game.DrillEvents += e => { if (e.Kind == DrillEventKind.BagHit) hits++; };
            yield return new WaitForSeconds(Drill.StartSeconds + 12f);
            yield return Screenshot("training_bag_camera.png");
            deadline = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < deadline && !_game.DrillResults) yield return null;
            Log($"sandbag through the camera: {bag.Punches} punches, {hits} landed, score {bag.Score}, best combo {bag.BestCombo}");
            Assert.IsTrue(_game.DrillResults, "the half minute ends");
            Assert.GreaterOrEqual(bag.Punches, 10, "the scripted punches reach the bag");
            Assert.AreEqual(bag.Punches, hits, "each one lands");
        }

        static void Log(string text) => Debug.Log($"[BoxingTest] {text}");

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
