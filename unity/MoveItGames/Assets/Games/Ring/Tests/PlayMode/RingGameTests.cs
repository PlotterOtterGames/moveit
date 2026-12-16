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
    /// <summary>
    /// Boks! in its scene: a whole bout with the person's side playing itself (screenshots ring_*.png in unity/captures),
    /// and the scripted boxer (fake_sender --script box: jabs, a held guard, steps aside, an uppercut, a body punch, a duck,
    /// a hook, a flurry) read through the camera pipeline into gloves, leans, the duck and punches.
    /// </summary>
    public class RingGameTests
    {
        const int MotionPort = 5041;

        Process _sender;
        RingGame _game;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
            RingGame.Autoplay = false;
            RingGame.StartOpponent = 0;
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
            RingGame.Autoplay = false;
            RingGame.StartOpponent = -1;
            if (_game != null) _game.HeldForTests = null;
            if (_sender != null && !_sender.HasExited) _sender.Kill();
            _sender?.Dispose();
            _sender = null;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            yield return null;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator Autoplay_ABoutFromTheBellToItsEnd()
        {
            RingGame.Autoplay = true;
            const int opponent = 3;
            _game.NewFight(opponent);
            var events = new List<FightEvent>();
            _game.Fight.OnEvent += events.Add;
            yield return new WaitForSeconds(0.5f);
            yield return Screenshot("ring_start.png");
            bool hitShot = false, downShot = false, blockShot = false;
            Time.timeScale = 3f;
            float deadline = Time.realtimeSinceStartup + 150f;
            while (Time.realtimeSinceStartup < deadline && _game.Fight.Phase != FightPhase.Over)
            {
                var batch = events.ToArray();
                events.Clear();
                foreach (var e in batch)
                {
                    if (!hitShot && e.Kind == FightEventKind.Landed && e.Fighter == 0) { hitShot = true; Time.timeScale = 1f; yield return Screenshot("ring_hit.png"); Time.timeScale = 3f; break; }
                    if (!blockShot && e.Kind == FightEventKind.Blocked) { blockShot = true; Time.timeScale = 1f; yield return Screenshot("ring_block.png"); Time.timeScale = 3f; break; }
                    if (!downShot && e.Kind == FightEventKind.Knockdown) { downShot = true; Time.timeScale = 1f; yield return new WaitForSeconds(0.6f); yield return Screenshot("ring_down.png"); Time.timeScale = 3f; break; }
                }
                yield return null;
            }
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.3f);
            yield return Screenshot("ring_end.png");
            var f = _game.Fight;
            Log($"autoplay against {RingRoster.Opponents[opponent].Name}: {f.End}, winner {f.Winner}, {f.Time:0} s; " +
                $"you {f.Fighters[0].Landed}/{f.Fighters[0].Thrown}, them {f.Fighters[1].Landed}/{f.Fighters[1].Thrown}");
            Assert.AreEqual(FightPhase.Over, f.Phase, "the bout ended");
            Assert.Greater(f.Fighters[0].Thrown, 3);
            Assert.Greater(f.Fighters[1].Thrown, 3);
            Assert.Greater(f.Fighters[0].Landed, 0);
            Assert.IsTrue(hitShot);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheScriptedBoxer_ThroughTheCamera_GlovesLeansAndPunches()
        {
            var thrown = new List<FightEvent>();
            _game.NewFight(0);
            StartFakePlayer("box");
            float deadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < deadline && (MotionSystem.Instance.ActiveBody == null || !MotionSystem.Instance.ActiveBody.IsTracking)) yield return null;
            Assert.IsNotNull(MotionSystem.Instance.ActiveBody, "the scripted boxer is seen");
            _game.NewFight(0);
            _game.Fight.OnEvent += e => { if (e.Kind == FightEventKind.Thrown && e.Fighter == 0) thrown.Add(e); };
            var kindsBy = new Dictionary<PunchKind, int>();
            _game.Fight.OnEvent += e => { if (e.Kind == FightEventKind.Thrown && e.Fighter == 0) kindsBy[e.Punch] = kindsBy.TryGetValue(e.Punch, out var n) ? n + 1 : 1; };
            int landedOrBlocked = 0;
            _game.Fight.OnEvent += e =>
            {
                if (e.Fighter == 0 && (e.Kind == FightEventKind.Landed || e.Kind == FightEventKind.Blocked)) landedOrBlocked++;
            };
            var shapes = new HashSet<PunchKind>();
            bool leanLeft = false, leanRight = false, back = false, guard = false, low = false;
            bool shotLean = false, shotBack = false;
            float away = 0f;
            float until = Time.realtimeSinceStartup + 45f;
            yield return new WaitForSeconds(1f);
            yield return Screenshot("ring_camera.png");
            while (Time.realtimeSinceStartup < until)
            {
                var me = _game.Fight.Fighters[0];
                if (_game.Fight.Phase == FightPhase.Over) _game.NewFight(0);
                Assert.AreEqual("camera", _game.InputSource);
                leanLeft |= me.Lean < -0.12f;
                leanRight |= me.Lean > 0.12f;
                back |= me.Down > 0.12f;
                guard |= me.Input.LeftHeld.y > 0.08f && me.Input.RightHeld.y > 0.08f;
                low |= RingRules.IsLow(me.Input.LeftHeld) || RingRules.IsLow(me.Input.RightHeld);
                // the gloves are the hands: a glove that isn't punching stands where its hand is
                foreach (var g in new[] { me.Left, me.Right })
                    if (g.State == PunchState.Ready && g.KnockLeft <= 0f) away = Mathf.Max(away, Vector3.Distance(g.Position, me.RestOf(g.Side)));
                if (!shotLean && Mathf.Abs(me.Lean) > 0.15f) { shotLean = true; yield return Screenshot("ring_camera_lean.png"); }
                if (!shotBack && me.Down > 0.15f) { shotBack = true; yield return Screenshot("ring_camera_back.png"); }
                yield return null;
            }
            foreach (var e in thrown) shapes.Add(e.Punch);
            var counts = new List<string>();
            foreach (var kv in kindsBy) counts.Add($"{kv.Key} {kv.Value}");
            Log($"scripted boxer: {thrown.Count} punches thrown ({string.Join(", ", counts)}), {landedOrBlocked} landed or blocked, " +
                $"{_game.CameraPunches} read; lean left {leanLeft} right {leanRight}, back {back}, guard {guard}, a glove low {low}; a glove at rest at most {away:0.00} m from its hand");
            Assert.GreaterOrEqual(_game.CameraPunches, 8, "the scripted punches are read");
            Assert.GreaterOrEqual(shapes.Count, 2, "of more than one kind");
            Assert.IsTrue(shapes.Contains(PunchKind.Straight) || shapes.Contains(PunchKind.Jab),
                "the jabs from a raised guard read as straights and jabs");
            Assert.Greater(landedOrBlocked, 0);
            Assert.IsTrue(guard, "the held guard");
            Assert.IsTrue(leanLeft && leanRight, "steps to both sides");
            Assert.IsTrue(back, "the duck");
        }

        /// <summary>The free right hand punching at each height against gloves before the face, photographed as it meets
        /// something (ring_kind_*.png), and what each did.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator TheFreeHand_HitsWhereItGoes_AgainstAFaceGuard()
        {
            FighterInput Right(float x, float y) =>
                FighterInput.Guard(new Vector3(-0.22f, -0.28f, 0.2f), new Vector3(x, y, 0.3f));
            var kinds = new (string name, FighterInput hand, PunchKind kind, string expected)[]
            {
                ("face", Right(0.05f, 0.2f), PunchKind.Straight, "Blocked"),
                ("hook", Right(-0.1f, 0.15f), PunchKind.Hook, "landed on the head"),
                ("body", Right(0.05f, -0.25f), PunchKind.BodyJab, "landed on the body"),
                ("uppercut", Right(0.05f, 0.1f), PunchKind.Uppercut, "landed on the head"),
            };
            var results = new List<string>();
            var wanted = new List<string>();
            foreach (var k in kinds)
            {
                _game.NewFight(1);  // Dritan: gloves before the face
                _game.Cpu.Style.Still = true;  // it stands behind its guard: each punch meets it alone
                _game.HeldForTests = Right(0.22f, -0.28f);
                yield return new WaitForSeconds(1.8f);  // the round's banner gone
                var events = new List<FightEvent>();
                _game.Fight.OnEvent += events.Add;
                _game.HeldForTests = k.hand;
                Assert.IsTrue(_game.Fight.Punch(0, 1, k.kind, 0.8f), k.name);
                Time.timeScale = 0.15f;  // photographed as it meets what it hits, slowed down
                string what = "nothing";
                float until = Time.realtimeSinceStartup + 4f;
                while (what == "nothing" && Time.realtimeSinceStartup < until)
                {
                    foreach (var e in events)
                        if (e.Fighter == 0 && (e.Kind == FightEventKind.Landed || e.Kind == FightEventKind.Blocked || e.Kind == FightEventKind.Missed))
                        {
                            what = e.Kind == FightEventKind.Landed ? $"landed on the {(e.Body ? "body" : "head")}" : e.Kind.ToString();
                            break;
                        }
                    yield return null;
                }
                yield return Screenshot($"ring_kind_{k.name}.png");
                Time.timeScale = 1f;
                yield return new WaitForSeconds(0.12f);
                yield return Screenshot($"ring_kind_{k.name}_after.png");
                results.Add($"{k.name}: {what}");
                wanted.Add($"{k.name}: {k.expected}");
            }
            _game.HeldForTests = null;
            Log("the free hand against a high guard: " + string.Join("; ", results));
            CollectionAssert.AreEqual(wanted, results);
        }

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

        static void Log(string message) => Debug.Log("[RingTest] " + message);
    }
}
