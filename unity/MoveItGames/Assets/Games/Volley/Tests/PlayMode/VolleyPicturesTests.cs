using System.Collections;
using System.Collections.Generic;
using System.IO;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MoveIt.Games.Volley.Tests
{
    /// <summary>Every screen and every move of Volejboll!, to look at (unity/captures/volley). It plays itself; nothing is remembered.</summary>
    public class VolleyPicturesTests
    {
        VolleyGame _game;
        float _volume;
        (VolleyMode, VolleyFormat, VolleyDifficulty) _saved;
        readonly HashSet<string> _taken = new HashSet<string>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "TV");
#endif
            Time.timeScale = 1f;
            _volume = AudioListener.volume;
            AudioListener.volume = 0f;
            _taken.Clear();
            VolleyGame.Autoplay = false;
            SceneManager.LoadScene("Volley");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<VolleyGame>();
            Assert.IsNotNull(_game, "Volley scene has no VolleyGame");
            Assert.AreEqual("", _game.Sounds.Missing.Trim(), "sounds missing");
            _saved = (_game.Menu.Mode, _game.Menu.Format, _game.Menu.Difficulty);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            AudioListener.volume = _volume;
            VolleyGame.Autoplay = false;
            (_game.Menu.Mode, _game.Menu.Format, _game.Menu.Difficulty) = _saved;
            _game.Menu.Save();
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            yield return null;
        }

        void Choose(VolleyMode mode, VolleyFormat format, VolleyDifficulty difficulty) => (_game.Menu.Mode, _game.Menu.Format, _game.Menu.Difficulty) = (mode, format, difficulty);

        IEnumerator Picture(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures/volley"));
            Directory.CreateDirectory(dir);
            float scale = Time.timeScale;
            Time.timeScale = 0f;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null;
            Time.timeScale = scale;
            _taken.Add(name);
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator Title_Intro_Hints()
        {
            Choose(VolleyMode.Solo, VolleyFormat.Match, VolleyDifficulty.Easy);
            yield return new WaitForSeconds(2.2f);
            yield return Picture("title");
            Choose(VolleyMode.Versus, VolleyFormat.Match, VolleyDifficulty.Hard);
            _game.Menu.Selected = VolleyMenu.Row.Difficulty;
            yield return new WaitForSeconds(2.0f);
            yield return Picture("title_two");
            Choose(VolleyMode.Solo, VolleyFormat.Match, VolleyDifficulty.Easy);
            _game.FirstServer = 1;
            _game.Continue();
            yield return new WaitForSeconds(1.2f);
            yield return Picture("intro");
            yield return new WaitForSeconds(1.0f);
            yield return Picture("intro_back");
            float end = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < end && !_taken.Contains("hint_low"))
            {
                var c = _game.Match.Next;
                if (_game.Current == VolleyGame.Phase.Playing && c.Active && c.Team == 0 && c.Time - _game.Match.Time < 0.35) yield return Picture("hint_low");
                yield return null;
            }
            Assert.IsTrue(_taken.Contains("hint_low"));
        }

        /// <summary>A match that plays itself: every move at its moment.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator EveryMove()
        {
            VolleyGame.Autoplay = true;
            Choose(VolleyMode.Solo, VolleyFormat.Match, VolleyDifficulty.Medium);
            _game.Continue();
            VolleyEvent last = default;
            float at = -9f;
            float landed = -9f, netted = -9f;
            _game.MatchEvents += e =>
            {
                if (e.Kind == VolleyEventKind.Touch) { last = e; at = Time.time; }
                if (e.Kind == VolleyEventKind.Land) landed = Time.time;
                if (e.Kind == VolleyEventKind.Net) netted = Time.time;
                if (e.Kind == VolleyEventKind.Point) at = Time.time;
            };
            float end = Time.realtimeSinceStartup + 80f;
            while (Time.realtimeSinceStartup < end && _game.Current is VolleyGame.Phase.Intro or VolleyGame.Phase.Playing)
            {
                var m = _game.Match;
                float since = Time.time - at;
                var c = m.Next;
                double until = c.Active ? c.Time - m.Time : 9;
                string want = null;
                bool Need(string n) => !_taken.Contains(n);
                bool touch = last.Kind == VolleyEventKind.Touch;
                if (m.Phase == VolleyPhase.Serve && _game.Current == VolleyGame.Phase.Playing && m.Server.Team == 0 && Need("serve_hold")) want = "serve_hold";
                else if (m.Phase == VolleyPhase.Toss && until < 0.12 && Need("serve_toss") && m.Server.Team == 0) want = "serve_toss";
                else if (c.Active && c.Team == 0 && c.Number == 1 && until < 0.10 && Need("bump_ready")) want = "bump_ready";
                else if (touch && last.Team == 0 && last.Touch == Touch.Bump && since > 0.05f && Need("bump")) want = "bump";
                else if (c.Active && c.Team == 0 && c.Number == 2 && until < 0.06 && Need("set_ready")) want = "set_ready";
                else if (touch && last.Team == 0 && last.Touch == Touch.Set && since > 0.06f && Need("set")) want = "set";
                else if (c.Active && c.Team == 0 && c.Number == 3 && until < 0.42 && until > 0.3 && Need("spike_gather")) want = "spike_gather";
                else if (c.Active && c.Team == 0 && c.Number == 3 && until < 0.10 && Need("spike_cocked")) want = "spike_cocked";
                else if (touch && last.Team == 0 && last.Touch == Touch.Spike && since < 0.04f && Need("spike_hit")) want = "spike_hit";
                else if (touch && last.Team == 0 && last.Touch == Touch.Spike && since > 0.12f && since < 0.3f && Need("spike_through")) want = "spike_through";
                else if (m.Coming.Active && m.Coming.HitTime - m.Time < 0.12 && m.Coming.Kind == Attack.Smash && Need("threat_smash")) want = "threat_smash";
                else if (m.Coming.Active && m.Coming.HitTime - m.Time < 0.12 && m.Coming.Kind == Attack.Tip && Need("threat_tip")) want = "threat_tip";
                else if (touch && last.Touch == Touch.Block && since > 0.02f && Need("block")) want = "block";
                else if (touch && last.Touch == Touch.Shank && since > 0.15f && Need("shank")) want = "shank";
                else if (_game.Match.Players[2].DiveAt > 0 && m.Time - _game.Match.Players[2].DiveAt is > 0.05 and < 0.4 && Need("dive_far")) want = "dive_far";
                else if (_game.Match.Players[0].DiveAt > 0 && m.Time - _game.Match.Players[0].DiveAt is > 0.05 and < 0.4 && Need("dive_near")) want = "dive_near";
                else if (Time.time - netted is > 0.08f and < 0.4f && Need("net")) want = "net";
                else if (Time.time - landed is > 0.06f and < 0.3f && Need("land")) want = "land";
                else if (m.Phase == VolleyPhase.PointOver && m.PointWinner == 0 && since > 1.0f && Need("point_ours")) want = "point_ours";
                else if (m.Phase == VolleyPhase.PointOver && m.PointWinner == 1 && since > 1.0f && Need("point_theirs")) want = "point_theirs";
                else if (m.Phase == VolleyPhase.PointOver && m.PointWinner == 0 && since > 1.55f && !Need("point_ours") && Need("point_ours_2")) want = "point_ours_2";
                if (want != null) yield return Picture(want);
                else yield return null;
            }
            Debug.Log("[VolleyTest] taken: " + string.Join(" ", _taken));
            foreach (string n in new[] { "bump", "set", "spike_cocked", "spike_hit", "land" }) Assert.IsTrue(_taken.Contains(n), $"no picture of {n}");
        }

        /// <summary>Each move from near by, eight pictures of it in a row (strip_*.png).</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Strips()
        {
            VolleyGame.Autoplay = true;
            Choose(VolleyMode.Solo, VolleyFormat.Match, VolleyDifficulty.Medium);
            _game.Continue();
            yield return Until(() => _game.Current == VolleyGame.Phase.Playing, 6f);
            float end = Time.realtimeSinceStartup + 85f;
            while (Time.realtimeSinceStartup < end && _taken.Count < 11 && _game.Current == VolleyGame.Phase.Playing)
            {
                var m = _game.Match;
                var c = m.Next;
                double until = c.Active ? c.Time - m.Time : 9;
                string want = null;
                VolleyPlayer who = null;
                bool Need(string n) => !_taken.Contains(n);
                if (m.Phase == VolleyPhase.Toss && until < 0.45 && Need("strip_serve")) (want, who) = ("strip_serve", m.Server);
                else if (c.Active && c.Number == 1 && until < 0.35 && !c.Dive && c.Reachable && Need("strip_bump")) (want, who) = ("strip_bump", c.Player);
                else if (c.Active && c.Number == 2 && until < 0.35 && Need("strip_set")) (want, who) = ("strip_set", c.Player);
                else if (m.Coming.Active && m.Coming.HitTime - m.Time < 0.5 && m.Coming.Kind == Attack.Smash && m.Coming.Blocker != null && m.Coming.Blocker.BlockAt > 0 && Need("strip_block")) (want, who) = ("strip_block", m.Coming.Blocker);
                else if (c.Active && c.Number == 3 && c.Team == 0 && until < 0.62 && Need("strip_spike")) (want, who) = ("strip_spike", c.Player);
                else if (m.Coming.Active && m.Coming.Kind == Attack.Tip && m.Time >= m.Coming.TellAt && m.Coming.HitTime - m.Time < 0.55 && Need("strip_tip")) (want, who) = ("strip_tip", m.Coming.Hitter);
                else if (m.Phase == VolleyPhase.PointOver && Need("strip_glad")) (want, who) = ("strip_glad", m.Players[2 * m.PointWinner]);
                else if (m.Phase == VolleyPhase.PointOver && Need("strip_sorry")) (want, who) = ("strip_sorry", m.Players[2 * (1 - m.PointWinner)]);
                else if (m.Phase == VolleyPhase.PointOver && Need("strip_glad_2")) (want, who) = ("strip_glad_2", m.Players[2 * m.PointWinner + 1]);
                else foreach (var p in m.Players) if (p.DiveAt > 0 && m.Time > p.DiveAt - 0.4 && m.Time < p.DiveAt && Need("strip_dive")) (want, who) = ("strip_dive", p);
                if (want != null) yield return Strip(want, who, want.StartsWith("strip_glad") || want == "strip_sorry" ? 0.26f : want == "strip_dive" ? 0.17f : 0.105f);
                else yield return null;
            }
            Debug.Log("[VolleyTest] strips: " + string.Join(" ", _taken));
        }

        IEnumerator Strip(string name, VolleyPlayer who, float every)
        {
            const int n = 8, w = 470, h = 700;
            var sheet = new Texture2D(w * n / 2, h * 2, TextureFormat.RGB24, false);
            var view = _game.Views[who.Index];
            float face = who.Team == 0 ? 1f : -1f, next = Time.time;
            Time.timeScale = 0.3f;
            for (int i = 0; i < n; i++)
            {
                while (Time.time < next) { Look(); yield return null; }
                Look();
                next += every;
                yield return new WaitForEndOfFrame();
                sheet.ReadPixels(new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h), i % 4 * w, i < 4 ? h : 0);
            }
            sheet.Apply();
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures/volley"));
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), sheet.EncodeToPNG());
            Object.Destroy(sheet);
            Time.timeScale = 1f;
            _game.View.Fixed = null;
            _taken.Add(name);

            void Look()
            {
                var f = view.Feet;
                f.y = 0f;
                _game.View.Fixed = (f + new Vector3(-3.6f * face, 1.35f, 2.4f * face), f + new Vector3(0f, 1.05f, 0.1f * face), 50f);
            }
        }

        /// <summary>A tournament won: morning, the bracket, golden, sunset, the cup; then two on two halves; then lost.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Tournament_Versus_Results()
        {
            VolleyGame.Autoplay = true;
            Choose(VolleyMode.Solo, VolleyFormat.Tournament, VolleyDifficulty.Easy);
            _game.Continue();
            for (int round = 0; round < 3; round++)
            {
                if (round == 1) { yield return new WaitForSeconds(1.2f); yield return Picture("intro_round"); }
                yield return Until(() => _game.Current == VolleyGame.Phase.Playing, 8f);
                yield return Until(() => _game.Match.Phase == VolleyPhase.Rally && _game.Match.Crossings >= 1, 12f);
                yield return Picture("hour_" + round);
                _game.Match.Award(0);
                yield return Until(() => _game.Current == VolleyGame.Phase.MatchEnd, 2f);
                yield return new WaitForSeconds(1.6f);
                if (round != 1) yield return Picture(round == 0 ? "won" : "cup");
                yield return Until(() => _game.Current is VolleyGame.Phase.Bracket or VolleyGame.Phase.Results, 8f);
                if (round == 2) break;
                yield return new WaitForSeconds(1.6f);
                yield return Picture("bracket_" + round);
                _game.Continue();
            }
            yield return new WaitForSeconds(1.5f);
            yield return Picture("results");
            Choose(VolleyMode.Versus, VolleyFormat.Match, VolleyDifficulty.Medium);
            _game.GetType().GetMethod("StartRun", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(_game, new object[] { VolleyMode.Versus });
            yield return new WaitForSeconds(1.2f);
            yield return Picture("versus_intro");
            yield return Until(() => _game.Current == VolleyGame.Phase.Playing && _game.Match.Phase == VolleyPhase.Rally && _game.Match.Crossings >= 1 && _game.Match.TeamTouches >= 1, 14f);
            yield return Picture("versus");
            _game.Match.Award(1);
            yield return Until(() => _game.Current == VolleyGame.Phase.MatchEnd, 2f);
            yield return new WaitForSeconds(1.2f);
            yield return Picture("versus_won");
        }

        static IEnumerator Until(System.Func<bool> when, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end && !when()) yield return null;
        }
    }
}
