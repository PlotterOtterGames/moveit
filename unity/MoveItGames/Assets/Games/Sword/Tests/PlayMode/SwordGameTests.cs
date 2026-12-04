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
    /// Shpata! in its scene (the overhaul of 2026-11-24): the climb's map and every place (its map, its intro, its duel from
    /// behind the see-through hero, the opponent's tell; screenshots sword_*.png in unity/captures), a duel played by the
    /// scripted duellist (fake_sender --script sword: slashes both ways, a chop, a two-handed chop, both shields, leans, a
    /// jump, a duck, both arms up) through the camera pipeline, a won duel (the teeter, the push, the fall from the side,
    /// the splash, the winner, the results), and two players against each other and together (--script sword_duo
    /// --alternate: one person per packet, like the box).
    /// </summary>
    public class SwordGameTests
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
        public IEnumerator TheMap_AndEveryPlace_TheIntro_TheDuel_TheTell()
        {
            yield return new WaitForSeconds(1.2f);
            yield return Screenshot("sword_map.png");
            _game.OpenAll(SwordDifficulty.Easy);
            for (int place = 0; place < SwordCampaign.Stages.Length; place++)
            {
                int duel = place * SwordCampaign.FightsPerStage + SwordCampaign.FightsPerStage - 1;
                _game.Choose(SwordDifficulty.Easy, duel);
                yield return new WaitForSeconds(0.8f);
                yield return Screenshot($"sword_place{place}_map.png");
                _game.BeginIntro(0);
                yield return new WaitForSeconds(0.7f);
                yield return Screenshot($"sword_place{place}_intro.png");
                yield return new WaitForSeconds(1.5f);
                if (place == 0) yield return Screenshot("sword_intro_vs.png");
                yield return WaitFor(() => _game.Current == SwordGame.Phase.Duel, 8f);
                Assert.AreEqual(SwordGame.Phase.Duel, _game.Current, "the duel starts after the intro");
                yield return WaitFor(() => _game.Duel.Phase == DuelPhase.Fighting, 5f);
                yield return new WaitForSeconds(0.8f);
                yield return Screenshot($"sword_place{place}_duel.png");
                // its tell: the champion's power cut drawn back (no prompt: its body shows it)
                var d = _game.Duel;
                d.SetLine(0f);
                d.Throw(d.Opponent.Specials.Length > 0 ? d.Opponent.Specials[0] : Cut.Chop);
                yield return WaitFor(() => d.Foe.Act == Act.WindUp && d.Foe.ActTime > d.Foe.ActLength * 0.6f, 3f);
                yield return Screenshot($"sword_place{place}_tell.png");
                Log($"place {place}: {SwordCampaign.Opponent(duel).Id} ({d.Opponent.Name}), its tell {d.Foe.Attack.Cut}, act {d.Foe.Act}");
                // back to the map for the next place
                typeof(SwordGame).GetMethod("SetPhase", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(_game, new object[] { SwordGame.Phase.Waiting });
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheScriptedDuellist_Cuts_Shields_Leans_Jumps_ThroughTheCamera()
        {
            int swung = 0, landed = 0, bounced = 0, theirs = 0, blocked = 0, dodged = 0, supers = 0;
            var kinds = new HashSet<Cut>();
            var sides = new HashSet<int>();
            _game.DuelEvents += e =>
            {
                if (e.Kind == DuelEventKind.Swung && e.Attacker == 0)
                {
                    swung++;
                    kinds.Add(e.Cut);
                    if (e.Cut == Cut.Slash) sides.Add(e.Side);
                }
                if (e.Kind == DuelEventKind.Landed && e.Attacker == 0)
                {
                    if (e.Outcome is Outcome.Hit or Outcome.Interrupted or Outcome.Broken) landed++;
                    else bounced++;
                }
                if (e.Kind == DuelEventKind.Landed && e.Attacker == 1)
                {
                    theirs++;
                    if (e.Outcome == Outcome.Blocked) blocked++;
                    if (e.Outcome == Outcome.Dodged) dodged++;
                }
                if (e.Kind == DuelEventKind.SuperStart && e.Fighter == 0) supers++;
            };
            StartFakePlayer("sword");
            yield return WaitFor(() => MotionSystem.Instance.ActiveBody != null && MotionSystem.Instance.ActiveBody.IsTracking, 8f);
            Assert.IsNotNull(MotionSystem.Instance.ActiveBody, "the scripted duellist is seen");
            // both hands up on the map start the duel (the first one, easy)
            yield return WaitFor(() => _game.Current != SwordGame.Phase.Waiting, 10f);
            if (_game.Current == SwordGame.Phase.Waiting) _game.BeginIntro(0);
            yield return WaitFor(() => _game.Current == SwordGame.Phase.Duel, 8f);
            Assert.AreEqual(SwordGame.Phase.Duel, _game.Current);
            bool high = false, front = false, leanLeft = false, leanRight = false, duck = false, jump = false, armsUp = false;
            var shots = new HashSet<string>();
            bool powered = false;
            float deadline = Time.realtimeSinceStartup + 80f;
            float started = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup < deadline && _game.Current == SwordGame.Phase.Duel)
            {
                var d = _game.Duel;
                var pose = d.Hero.LastPose;
                bool fighting = d.Phase == DuelPhase.Fighting;
                high |= pose.Shield == Guard.High;
                front |= pose.Shield == Guard.Front;
                leanLeft |= pose.Lean < 0;
                leanRight |= pose.Lean > 0;
                duck |= pose.Duck;
                jump |= pose.Jump;
                armsUp |= pose.ArmsUp;
                // keep the duel going (the platform's ends are the won duel's test): back to the middle near an edge
                if (fighting && Mathf.Abs(d.Line) > 1.1f) d.SetLine(0f);
                // the power full half way: the next both arms up is the super
                if (!powered && fighting && Time.realtimeSinceStartup - started > 35f)
                {
                    powered = true;
                    d.SetPower(0, 1f);
                }
                string shot = null;
                if (fighting && d.Time > 4.0 && !shots.Contains("duel")) shot = "duel";
                else if (fighting && d.Foe.Act == Act.WindUp && d.Foe.ActTime > d.Foe.ActLength * 0.5f && !shots.Contains("tell")) shot = "tell";
                else if (fighting && d.Hero.Act == Act.Strike && !shots.Contains("cut")) shot = "cut";
                else if (fighting && pose.Shield == Guard.High && !shots.Contains("shield_high")) shot = "shield_high";
                else if (fighting && pose.Shield == Guard.Front && !shots.Contains("shield_front")) shot = "shield_front";
                else if (fighting && pose.Lean != 0 && !shots.Contains("lean")) shot = "lean";
                else if (fighting && pose.Jump && !shots.Contains("jump")) shot = "jump";
                else if (d.Hero.Act == Act.Super && !shots.Contains("super")) shot = "super";
                if (shot != null)
                {
                    shots.Add(shot);
                    yield return Screenshot($"sword_{shot}.png");
                }
                yield return null;
            }
            var m = _game.MovesOf(0);
            Log($"swung {swung} (kinds {string.Join(", ", kinds)}, slash sides {string.Join(", ", sides)}), landed {landed}, bounced {bounced}; " +
                $"its cuts {theirs}: blocked {blocked}, dodged {dodged}; supers {supers}; high {high}, front {front}, lean left {leanLeft}, " +
                $"right {leanRight}, duck {duck}, jump {jump}, arms up {armsUp}; moves: raises {m.Raises}, returns {m.Returns}, " +
                $"lowered {m.Lowered}, slow {m.Slow}, cleaves {m.Cleaves}, glitches {m.Swings.Ignored}");
            Assert.GreaterOrEqual(swung, 12, "the scripted cuts reach the duel");
            Assert.GreaterOrEqual(landed + bounced, 10, "and arrive");
            Assert.That(kinds.Contains(Cut.Slash), "slashes");
            Assert.That(sides.Contains(1) && sides.Contains(-1), "slashes from both sides");
            Assert.That(kinds.Contains(Cut.Chop), "a chop");
            Assert.That(kinds.Contains(Cut.Cleave), "a two-handed chop");
            Assert.That(high && front, "both shields");
            Assert.That(leanLeft && leanRight, "leans both ways");
            Assert.That(duck, "the duck");
            Assert.That(jump, "the jump");
            Assert.That(armsUp, "both arms up");
            Assert.GreaterOrEqual(supers, 1, "the super from both arms up with the power full");
        }

        [UnityTest, Timeout(150000)]
        public IEnumerator AWonDuel_TheTeeter_TheFall_TheSplash_TheResults_OpenTheNext()
        {
            yield return new WaitForSeconds(0.8f);
            _game.Choose(SwordDifficulty.Easy, 0);
            _game.BeginIntro(0);
            yield return WaitFor(() => _game.Current == SwordGame.Phase.Duel, 8f);
            Assert.AreEqual(SwordGame.Phase.Duel, _game.Current);
            int rounds = 0;
            for (int ring = 0; ring < 4; ring++)
            {
                yield return WaitFor(() => _game.Duel.Phase is DuelPhase.Fighting or DuelPhase.Over, 10f);
                var d = _game.Duel;
                if (d.Phase == DuelPhase.Over) break;
                // the opponent at its edge, its shield down: one cut sends it into the water (no camera here)
                d.Passive = true;
                d.HoldGuard(Guard.Open, 5f);
                d.SetLine(d.EdgeFoe - d.Level.Gap * 0.5f - 0.12f);
                yield return new WaitForSeconds(0.5f);
                if (ring == 0) yield return Screenshot("sword_teeter.png");
                d.Swing(0, d.Time, Cut.Slash, 1, 8f);
                _game.Hero.Stroke(Cut.Slash, -1);
                yield return WaitFor(() => d.Phase == DuelPhase.Falling, 2f);
                Assert.AreEqual(DuelPhase.Falling, d.Phase, "the cut pushes it off its edge");
                Assert.AreEqual(1, d.Faller);
                rounds++;
                if (ring == 0)
                {
                    yield return new WaitForSeconds(0.2f);
                    yield return Screenshot("sword_push.png");
                    yield return new WaitForSeconds(0.45f);
                    yield return Screenshot("sword_fall.png");
                    yield return new WaitForSeconds(0.5f);
                    yield return Screenshot("sword_splash.png");
                }
                yield return WaitFor(() => d.Phase != DuelPhase.Falling, 8f);
            }
            var duel = _game.Duel;
            Assert.AreEqual(DuelPhase.Over, duel.Phase);
            Assert.IsTrue(duel.HeroWon);
            Assert.AreEqual(duel.Level.RoundsToWin, rounds, "a ring-out a round");
            yield return new WaitForSeconds(0.8f);
            yield return Screenshot("sword_winner.png");
            yield return WaitFor(() => _game.Current == SwordGame.Phase.Result, 8f);
            Assert.AreEqual(SwordGame.Phase.Result, _game.Current);
            yield return new WaitForSeconds(2.6f);
            yield return Screenshot("sword_results.png");
            Assert.IsTrue(_game.Progress.Won(SwordDifficulty.Easy, 0));
            Assert.IsTrue(_game.Progress.Unlocked(SwordDifficulty.Easy, 1));
            Assert.AreEqual(1, _game.SelectedDuel, "the map moved on to the next duel");
            Assert.AreEqual(3, duel.Stars, "never fell, a clean round: three stars");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TwoPlayers_Versus_EachCutsTheOther()
        {
            var swung = new int[2];
            int landed = 0;
            _game.DuelEvents += e =>
            {
                if (e.Kind == DuelEventKind.Swung) swung[e.Attacker]++;
                if (e.Kind == DuelEventKind.Landed) landed++;
            };
            _game.Choose(SwordDifficulty.Easy, 0, players: 1);
            yield return new WaitForSeconds(0.6f);
            yield return Screenshot("sword_two_map.png");
            StartFakePlayer("sword_duo", alternate: true);
            yield return WaitFor(() => _game.Current != SwordGame.Phase.Waiting, 16f);
            Assert.AreNotEqual(SwordGame.Phase.Waiting, _game.Current, "both hands up start the duel");
            Assert.AreEqual(1, _game.Mode, "against each other");
            yield return WaitFor(() => _game.Current == SwordGame.Phase.Duel, 8f);
            yield return WaitFor(() => _game.Duel.Phase == DuelPhase.Fighting, 5f);
            bool shot = false;
            float deadline = Time.realtimeSinceStartup + 28f;
            while (Time.realtimeSinceStartup < deadline && _game.Current == SwordGame.Phase.Duel)
            {
                var d = _game.Duel;
                if (d.Phase == DuelPhase.Fighting && Mathf.Abs(d.Line) > 1.1f) d.SetLine(0f);
                if (!shot && d.Phase == DuelPhase.Fighting && (d.Hero.Act == Act.Strike || d.Foe.Act == Act.Strike))
                {
                    shot = true;
                    yield return Screenshot("sword_versus.png");
                }
                yield return null;
            }
            Log($"versus: player 1 swung {swung[0]}, player 2 {swung[1]}, landed {landed}");
            Assert.GreaterOrEqual(swung[0], 3, "player 1's cuts reach their knight");
            Assert.GreaterOrEqual(swung[1], 3, "player 2's cuts reach theirs");
            Assert.GreaterOrEqual(landed, 4, "and arrive at each other");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TwoPlayers_Together_OneKnight_BothCutAndGuard()
        {
            int swung = 0, theirs = 0;
            _game.DuelEvents += e =>
            {
                if (e.Kind == DuelEventKind.Swung && e.Attacker == 0) swung++;
                if (e.Kind == DuelEventKind.Landed && e.Attacker == 1) theirs++;
            };
            _game.Choose(SwordDifficulty.Easy, 0, players: 2);
            StartFakePlayer("sword_duo", alternate: true);
            yield return WaitFor(() => _game.Current != SwordGame.Phase.Waiting, 16f);
            Assert.AreNotEqual(SwordGame.Phase.Waiting, _game.Current, "both hands up start the duel");
            Assert.AreEqual(2, _game.Mode, "together");
            yield return WaitFor(() => _game.Current == SwordGame.Phase.Duel, 8f);
            yield return WaitFor(() => _game.Duel.Phase == DuelPhase.Fighting, 5f);
            bool high = false, front = false, shot = false;
            float deadline = Time.realtimeSinceStartup + 28f;
            while (Time.realtimeSinceStartup < deadline && _game.Current == SwordGame.Phase.Duel)
            {
                var d = _game.Duel;
                if (d.Phase == DuelPhase.Fighting && Mathf.Abs(d.Line) > 1.1f) d.SetLine(0f);
                high |= d.Hero.LastPose.Shield == Guard.High;
                front |= d.Hero.LastPose.Shield == Guard.Front;
                if (!shot && d.Phase == DuelPhase.Fighting && d.Hero.Act == Act.Strike)
                {
                    shot = true;
                    yield return Screenshot("sword_together.png");
                }
                yield return null;
            }
            Log($"together: the knight swung {swung}, its cuts {theirs}, high {high}, front {front}");
            Assert.GreaterOrEqual(swung, 6, "both players' cuts reach the one knight");
            Assert.That(high && front, "either player's shield guards it");
        }

        static IEnumerator WaitFor(System.Func<bool> done, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < deadline && !done()) yield return null;
        }

        static void Log(string text) => Debug.Log($"[SwordTest] {text}");

        void StartFakePlayer(string script, bool alternate = false)
        {
            string serviceDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../motion-service-py"));
            string python = Path.Combine(serviceDir, ".venv/Scripts/python.exe");
            Assume.That(File.Exists(python), $"Python venv not found at {python}");
            _sender = Process.Start(new ProcessStartInfo(python, $"fake_sender.py --script {script} --port {MotionPort}{(alternate ? " --alternate" : "")}")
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
