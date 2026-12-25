using System;
using System.Collections;
using System.IO;
using System.Reflection;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace MoveIt.Games.Space.Tests
{
    /// <summary>The voyage through space, played in the game (2026-12-24 night). Pictures: unity/captures/voyage_*.png.</summary>
    public sealed class VoyageGameTests
    {
        const int Port = 5028;
        VoyageGame _game;
        System.Diagnostics.Process _sender;
        static Texture2D _last;

        [SetUp] public void Up() { VoyageGame.KeepNothing = true; }

        [TearDown]
        public void Down()
        {
            VoyageGame.Autoplay = VoyageGame.KeepNothing = false;
            VoyageGame.StartSystem = -1;
            Time.timeScale = 1f;
            Time.captureFramerate = 0;
            try { if (_sender != null && !_sender.HasExited) _sender.Kill(); } catch (Exception) { }
            _sender = null;
        }

        IEnumerator Load()
        {
            LogAssert.ignoreFailingMessages = false;
            SceneManager.LoadScene("Space");
            yield return null;
            yield return null;
            var m = MotionSystem.Instance;
            if (m != null) { m.enabled = false; typeof(MotionSystem).GetField("port", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(m, Port); m.enabled = true; }
            _game = Object.FindAnyObjectByType<VoyageGame>();
            Assert.IsNotNull(_game);
            float t = Time.realtimeSinceStartup;
            yield return Until(() => _game.Voyage != null, 30f);
            Debug.Log($"[Voyage] the system is there after {Time.realtimeSinceStartup - t:0.00} s");
        }

        static IEnumerator Until(Func<bool> done, float most)
        {
            float t = Time.realtimeSinceStartup;
            while (!done() && Time.realtimeSinceStartup - t < most) yield return null;
        }

        static IEnumerator For(float seconds) { float t = Time.time; while (Time.time - t < seconds) yield return null; }

        static IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures"));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), t.EncodeToPNG());
            if (_last != null) Object.Destroy(_last);
            _last = t;
        }

        /// <summary>Out among the planets of the first star: what one sees, and that nothing decides for him.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator OutAmongThePlanets_Pictures()
        {
            yield return Load();
            yield return For(1.6f);
            yield return Shot("voyage_title");
            int dark = 0;
            foreach (var c in _last.GetPixels32()) if (c.r < 70 && c.g < 60 && c.b < 60) dark++;
            Assert.Greater(dark, 60, "his suit is pale (no hair, no eyes)");
            var m = new Moves();
            var self = new Pilot(Pilot.Kind.Curious, 0.12f, 0.03f, 4) { Stays = 3f };
            bool auto = false;
            _game.Instead = () => { if (auto) return self.Step(Time.deltaTime, _game.Voyage); var now = m; m.Jump = false; return now; };
            yield return For(2.4f);
            yield return Shot("voyage_stand");
            // up and out: the ones he doesn't know are dark
            m = new Moves { Wings = true, Climb = 1f };
            yield return Until(() => _game.Voyage.Place == Place.Space, 12f);
            Assert.AreEqual(Place.Space, _game.Voyage.Place);
            yield return For(0.8f);
            yield return Shot("voyage_space");
            m = new Moves { Wings = true, Roll = 0.6f };
            yield return For(1.6f);
            m = new Moves { Wings = true };
            yield return For(1.2f);
            yield return Shot("voyage_space_b");
            auto = true;
            yield return Until(() => _game.Voyage.Place == Place.Space && Near(110f), 15f);
            yield return Shot("voyage_dark");
            yield return Until(() => _game.Voyage.Place == Place.Planet && _game.Voyage.Here != 0, 15f);
            yield return Shot("voyage_caught");
            int found = _game.Progress.Found;
            yield return Until(() => _game.Progress.Found > found || _game.Voyage.Stop.Found, 15f);
            auto = false;
            m = default;
            yield return For(0.45f);
            yield return Shot("voyage_wakes");
            yield return For(1.6f);
            // it goes on behind the horizon only as he goes there
            var stop = _game.Voyage.Stop;
            Assert.IsFalse(stop.Whole);
            yield return Shot("voyage_horizon");
            m = new Moves { Run = 1f };
            yield return For(1.3f);
            yield return Shot("voyage_runs");
            Time.timeScale = 2f;
            yield return Until(() => stop.Whole, 14f);
            Time.timeScale = 1f;
            Assert.IsTrue(stop.Whole);
            _game.ShowMap();
            yield return For(1.2f);
            yield return Shot("voyage_map");
            yield return Until(() => _game.Current == VoyageGame.State.Playing, 12f);
            Assert.AreEqual(VoyageGame.State.Playing, _game.Current);
        }

        bool Near(float metres) { var v = _game.Voyage; int i = v.Nearest(v.At, true); return i >= 0 && (v.Stops[i].At - v.At).magnitude - v.Stops[i].Radius < metres; }

        /// <summary>To a star one sees in the sky, without a cut; and a launch star there.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator ToAnotherStar_Pictures()
        {
            yield return Load();
            int first = _game.Voyage.System.Id, to = _game.Voyage.Doors[0].system;
            var way = _game.Voyage.Doors[0].way;
            _game.Instead = () =>
            {
                var v = _game.Voyage;
                return new Moves { Wings = true, Roll = Mathf.Clamp(Pilot.Side(v.Up, v.Ahead, way) * 1.5f, -1f, 1f), Climb = v.Place == Place.Planet ? 1f : Mathf.Clamp(way.y, -1f, 1f) };
            };
            yield return Until(() => _game.Voyage.Place == Place.Space && _game.Voyage.At.magnitude > _game.Voyage.System.Rim - 60f, 60f);
            yield return Shot("voyage_star_a");
            yield return Until(() => _game.Voyage.Place == Place.Warp, 30f);
            Assert.AreEqual(Place.Warp, _game.Voyage.Place, "off to the star");
            yield return Until(() => _game.Voyage.Along > 0.75f, 5f);
            yield return Shot("voyage_star_b");
            float worst = 0f, t = Time.realtimeSinceStartup;
            while (_game.Voyage.System.Id == first && Time.realtimeSinceStartup - t < 20f) { worst = Mathf.Max(worst, Time.unscaledDeltaTime); yield return null; }
            Assert.AreEqual(to, _game.Voyage.System.Id);
            yield return null;
            yield return Shot("voyage_star_c");
            yield return Until(() => _game.Voyage.Along > 0.45f || _game.Voyage.Place != Place.Warp, 5f);
            yield return Shot("voyage_star_d");
            yield return Until(() => _game.Voyage.Place == Place.Space, 6f);
            yield return For(0.5f);
            yield return Shot("voyage_star_e");
            Debug.Log($"[Voyage] from star to star: the longest picture {worst * 1000f:0} ms");
            // a launch star
            var stops = _game.Voyage.Stops;
            int on = stops.FindIndex(q => q.HasStar && q.Leads >= 0);
            var s = stops[on];
            _game.Voyage.Stand(on, Globe.Along(s.StarUp, Globe.Side(s.StarUp), 13f / s.Radius), Globe.Toward(Globe.Along(s.StarUp, Globe.Side(s.StarUp), 13f / s.Radius), s.StarUp));
            _game.Instead = () => default;
            _game.Eye.To(VoyageCamera.Shot.Foot, true);
            yield return For(2.6f);
            yield return Shot("voyage_launch_star");
            _game.Instead = () => Pilot.To(_game.Voyage, s.StarUp, 0f);
            yield return Until(() => _game.Voyage.Place == Place.Launch, 15f);
            Assert.AreEqual(Place.Launch, _game.Voyage.Place);
            yield return For(0.35f);
            yield return Shot("voyage_launch_a");
            yield return Until(() => _game.Voyage.Along > 0.6f || _game.Voyage.Place != Place.Launch, 7f);
            yield return Shot("voyage_launch_b");
            yield return Until(() => _game.Voyage.Place == Place.Planet && _game.Voyage.Him.Going == Going.Foot, 10f);
            Assert.AreEqual(s.Leads, _game.Voyage.Here);
        }

        /// <summary>One planet of every kind, asleep from space and awake from the ground (each in a system it is found in).</summary>
        [UnityTest, Timeout(400000), Explicit]
        public IEnumerator EveryKind_Pictures()
        {
            var g = new Galaxy();
            var only = Environment.GetEnvironmentVariable("YJET_KINDS");
            foreach (PlanetKind kind in Enum.GetValues(typeof(PlanetKind)))
            {
                if (!string.IsNullOrEmpty(only) && Array.IndexOf(only.Split(','), kind.ToString()) < 0) continue;
                var p = g.Planets.Find(q => q.World.Kind == kind);
                VoyageGame.StartSystem = p.System;
                yield return Load();
                Time.timeScale = 4f;
                yield return For(0.7f);
                _game.Instead = () => default;
                // before its first group of things
                var grown = Growth.On(_game.Voyage.Stops[p.Index].Ground);
                var up = new Vector3(0.3f, 0.8f, -0.4f).normalized;
                var ahead = Vector3.right;
                if (grown.Count > 0)
                {
                    var o = grown[0];
                    var from = Globe.Turned(Globe.Side(o.Up), o.Up, 1f);
                    up = Globe.Along(o.Up, from, 9f / p.Radius);
                    ahead = Globe.Toward(up, o.Up);
                }
                _game.Voyage.Stand(p.Index, up, ahead);
                _game.Voyage.Stops[p.Index].Horizon = 1000f;
                _game.Eye.To(VoyageCamera.Shot.Foot, true);
                yield return For(6.5f);
                Time.timeScale = 1f;
                yield return For(0.1f);
                yield return Shot($"voyage_kind_{kind}");
                yield return null;
                _game.Pictured = VoyageCamera.Shot.Whole;
                yield return For(0.1f);
                yield return Shot($"voyage_whole_{kind}");
            }
        }

        /// <summary>A film of him exploring by himself, thirty pictures a second, into unity/captures/film (film.sh makes it one).</summary>
        [UnityTest, Timeout(900000), Explicit]
        public IEnumerator Film()
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures/film"));
            Directory.CreateDirectory(folder);
            foreach (string old in Directory.GetFiles(folder, "f*.jpg")) File.Delete(old);
            yield return Load();
            Time.captureFramerate = 30;
            var self = new Pilot(Pilot.Kind.Curious, 0.15f, 0.05f, int.TryParse(Environment.GetEnvironmentVariable("YJET_SEED"), out int seed) ? seed : 2) { Stays = 8f };
            int n = 0, after = 0;
            while (n < 3300 && after < 540)
            {
                // (four planets, then off to another star he sees)
                self.Far = _game.Voyage != null && _game.Voyage.System.Id == _game.Galaxy.Home && _game.Progress.Found >= 4;
                if (n == 80) _game.Instead = () => self.Step(Time.deltaTime, _game.Voyage);
                yield return new WaitForEndOfFrame();
                var t = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, $"f{n++:0000}.jpg"), t.EncodeToJPG(92));
                Object.Destroy(t);
                if (_game.Voyage != null && _game.Voyage.System.Id != _game.Galaxy.Home) after++;
            }
            Time.captureFramerate = 0;
            Debug.Log($"[Voyage] film: {n} pictures, {_game.Progress.Found} found");
        }

        [UnityTest, Timeout(200000)]
        public IEnumerator ByHimself_ThroughTwoSystems()
        {
            VoyageGame.Autoplay = true;
            yield return Load();
            Time.timeScale = 3f;
            float t = Time.time;
            int first = _game.Progress.System;
            yield return Until(() => _game.Progress.System != first && _game.Progress.Found >= 6, 100f);
            Debug.Log($"[Voyage] by himself: {_game.Progress.Found} found in {Time.time - t:0} s");
            Assert.GreaterOrEqual(_game.Progress.Found, 6);
            var again = new GalaxyProgress(_game.Galaxy, _game.Progress.Save());
            Assert.AreEqual(_game.Progress.Found, again.Found);
            Assert.AreEqual(_game.Progress.System, again.System);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ABody_Runs_Jumps_Flies_AndLands()
        {
            yield return Load();
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../motion-service-py"));
            _sender = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = Path.Combine(root, ".venv/Scripts/python.exe"), Arguments = $"fake_sender.py --script explore --port {Port} --video-control-port 0", WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
            });
            yield return Until(() => _game.Current == VoyageGame.State.Playing, 25f);
            Assert.AreEqual(VoyageGame.State.Playing, _game.Current, "both hands up start it");
            float ran = 0f, flew = 0f, right = 0f, left = 0f, until = Time.time + 40f;
            int jumps = 0, landed = 0;
            bool seen = false;
            while (Time.time < until)
            {
                var v = _game.Voyage;
                if (v != null)
                {
                    var h = v.Him;
                    bool planet = v.Place == Place.Planet;
                    if (planet && h.Going == Going.Foot && h.Pace > 4f) ran += Time.deltaTime;
                    if (v.Place == Place.Space && v.Wings || planet && h.Going == Going.Jet) { flew += Time.deltaTime; right = Mathf.Max(right, v.Lean); left = Mathf.Min(left, v.Lean); }
                    if (planet) foreach (var d in h.Deeds) { if (d.what == Deed.Jumped) jumps++; if (d.what is Deed.Landed or Deed.Splashed && h.Going == Going.Foot) landed++; }
                    if (!seen && v.Lean > 0.5f) { seen = true; yield return Shot("voyage_body"); }
                }
                yield return null;
            }
            Debug.Log($"[Voyage] the body: ran {ran:0.0} s, flew {flew:0.0} (lean {left:0.00} .. {right:0.00}), {jumps} jumps, {landed} landings, {_game.Progress.Found} found");
            Assert.Greater(ran, 2f);
            Assert.Greater(flew, 6f);
            Assert.Greater(landed, 1);
            Assert.Greater(right, 0.5f);
            Assert.Less(left, -0.5f);
        }
    }
}
