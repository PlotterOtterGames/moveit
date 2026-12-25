using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MoveIt.Games.Dress.Tests
{
    /// <summary>
    /// Vishu! end to end: motion-service-py/fake_sender.py (a scripted player and a drawn camera picture) -> UDP -> the
    /// Dress scene. Screenshots go to unity/captures/dress_*.png for a visual check.
    /// </summary>
    public class DressGameTests
    {
        const int MotionPort = 5015, VideoPort = 5018, ControlPort = 5019;

        Process _sender;
        DressGame _game;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "TV");   // the screenshots as on the TV, whatever the editor's window is
            yield return null;
#endif
            foreach (var key in new[] { "dress.look", "dress.progress", "dress.rightHand" }) PlayerPrefs.DeleteKey(key);
            CameraFeed.VideoPort = VideoPort;
            CameraFeed.ControlPort = ControlPort;
            SceneManager.LoadScene("Dress");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<DressGame>();
            Assert.IsNotNull(_game, "Dress scene has no DressGame");
            var motion = MotionSystem.Instance;
            motion.enabled = false;
            typeof(MotionSystem).GetField("port", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(motion, MotionPort);
            motion.enabled = true;
            typeof(BodyHands).GetField("mouseFallback", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(BodyHands.Instance, false);
            typeof(DressGame).GetField("_introUntil", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_game, 0f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            DressJudges.OldWay = false;
            if (_sender != null && !_sender.HasExited) _sender.Kill();
            _sender?.Dispose();
            _sender = null;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);
            // the game saves the outfit when it goes away: let it, then forget it (the next test starts fresh)
            if (_game != null) Object.Destroy(_game.gameObject);
            yield return null;
            CameraFeed.VideoPort = 5006;
            CameraFeed.ControlPort = 5007;
            foreach (var key in new[] { "dress.look", "dress.progress", "dress.rightHand" }) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }

        /// <summary>The scripted player dresses itself with its hands: categories on the left, items on the right.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Mirror_TheHandsDressThePlayer_AndTheClothesFollow()
        {
            Assert.AreEqual(0, _game.Look.Count, "a fresh start");
            Start("dress", once: true);
            bool shotWings = false, shotArms = false, doll = true;
            float deadline = Time.realtimeSinceStartup + 60f;
            Vector2 crownBefore = default;
            float start = Time.realtimeSinceStartup;
            while (!_sender.HasExited && Time.realtimeSinceStartup < deadline)
            {
                float t = Time.realtimeSinceStartup - start;
                if (!shotWings && _game.Look.Effect != Effect.None)
                {
                    shotWings = true;
                    crownBefore = _game.Outfit.SlotCenter[(int)Slot.Head];
                    yield return Screenshot("dress_mirror.png");
                }
                if (shotWings && !shotArms && t > 31.6f)   // the script's "arms up and out" (30.4 .. 32.8 s)
                {
                    shotArms = true;
                    doll = _game.ShowingDoll;       // (asked while the player is there: on a busy computer the script's end is noticed after they are gone)
                    yield return Screenshot("dress_arms_up.png");
                }
                yield return null;
            }
            Assert.IsTrue(_sender.HasExited, "fake_sender.py --script dress did not finish in time");
            yield return Screenshot("dress_end.png");

            var feed = _game.Feed;
            Assert.IsNotNull(feed);
            Assert.Greater(feed.FramesReceived, 100, "the camera picture arrives");
            Assert.IsFalse(doll, "the player is dressed, not the doll");
            UnityEngine.Debug.Log($"[Test] look {_game.Look.Save()}, crop {_game.Crop}, torso {_game.Pose.T:0} px");
            Assert.AreEqual("bottom_ballgown", _game.Look.Worn(Slot.Bottom)?.Id, "left hand on Skirts, right hand on the first one");
            Assert.AreEqual("top_princess", _game.Look.Worn(Slot.Top)?.Id);
            Assert.AreEqual("hair_long", _game.Look.Worn(Slot.Hair)?.Id);
            Assert.AreEqual("head_crown", _game.Look.Worn(Slot.Head)?.Id);
            Assert.AreEqual("back_fairy", _game.Look.Worn(Slot.Back)?.Id);
            Assert.AreEqual(1, _game.Look.Shade[(int)Slot.Back], "choosing the wings again gave them their second colour");
            Assert.AreEqual(Effect.Sparkles, _game.Look.Effect, "the magic button");
            Assert.IsNull(_game.Look.Worn(Slot.Face), "nothing else was put on by accident");
            Assert.IsNull(_game.Look.Worn(Slot.Hand));
            Assert.AreEqual(Slot.Back, _game.Category);
            // the clothes are drawn on the body: the crown above the shoulders, the skirt below them
            var outfit = _game.Outfit;
            Assert.IsTrue(outfit.SlotDrawn[(int)Slot.Head] && outfit.SlotDrawn[(int)Slot.Bottom]);
            Assert.Greater(outfit.SlotCenter[(int)Slot.Head].y, _game.Pose.ShoulderC.y + 0.5f * _game.Pose.T);
            Assert.Less(outfit.SlotCenter[(int)Slot.Bottom].y, _game.Pose.ShoulderC.y - 0.8f * _game.Pose.T);
            Assert.AreNotEqual(crownBefore, outfit.SlotCenter[(int)Slot.Head], "the crown moved with the player");
            Assert.Greater(outfit.Glints.Count, 0, "the crown's points catch the light");
        }

        /// <summary>
        /// The scripted player turns 45 and 90 degrees, 60 the other way, then spins: the outfit wraps around the body
        /// (front and back) and is drawn all along; screenshots at each angle (dress_turn_*.png).
        /// </summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator Turning_TheClothesWrapAroundTheBody()
        {
            foreach (var (slot, item) in new[] { (Slot.Top, 0), (Slot.Bottom, 0), (Slot.Hair, 0), (Slot.Head, 0), (Slot.Back, 0) })
                _game.Wear(slot, item);
            _game.Look.Effect = Effect.None;
            Start("turn", once: true);
            yield return WaitFor(() => _game.Pose.Valid && !_game.ShowingDoll, 20f, "the player is seen");
            var shots = new (float deg, string name)[] { (40f, "45"), (80f, "90"), (-55f, "left60"), (135f, "135"), (178f, "back"), (270f, "270") };
            var taken = new bool[shots.Length];
            float maxYaw = 0f, minYaw = 0f;
            int frames = 0, missing = 0;
            float deadline = Time.realtimeSinceStartup + 45f;
            while (!_sender.HasExited && Time.realtimeSinceStartup < deadline)
            {
                float yaw = _game.Pose.Yaw * Mathf.Rad2Deg;
                maxYaw = Mathf.Max(maxYaw, yaw);
                minYaw = Mathf.Min(minYaw, yaw);
                if (!_game.ShowingDoll)
                {
                    frames++;
                    if (!_game.Outfit.SlotDrawn[(int)Slot.Top] || !_game.Outfit.SlotDrawn[(int)Slot.Bottom]) missing++;
                }
                for (int i = 0; i < shots.Length; i++)
                {
                    if (taken[i] || (shots[i].deg > 0f ? yaw < shots[i].deg : yaw > shots[i].deg)) continue;
                    taken[i] = true;
                    UnityEngine.Debug.Log($"[Test] turned {yaw:0} deg (head {_game.Pose.HeadYaw * Mathf.Rad2Deg:0}): dress_turn_{shots[i].name}.png");
                    yield return Screenshot($"dress_turn_{shots[i].name}.png");
                }
                yield return null;
            }
            Assert.IsTrue(_sender.HasExited, "fake_sender.py --script turn did not finish in time");
            UnityEngine.Debug.Log($"[Test] turn range {minYaw:0} .. {maxYaw:0} deg, {missing} of {frames} frames without the dress");
            Assert.Greater(maxYaw, 300f, "the spin is followed all the way round");
            Assert.Less(minYaw, -50f, "the turn to the left");
            Assert.AreEqual(0, missing, "the dress is drawn at every angle");
            Assert.IsTrue(Array.TrueForAll(taken, x => x), "every angle was reached");
        }

        /// <summary>A fashion show: the theme, dressing, the runway (three poses the scripted player strikes), the judges.</summary>
        [UnityTest, Timeout(150000)]
        public IEnumerator Show_ThePosesCount_AndTheJudgesGiveStars()
        {
            typeof(DressGame).GetField("poseSeconds", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_game, 12f);
            Start("runway", once: false);
            yield return WaitFor(() => _game.Pose.Valid && !_game.ShowingDoll, 20f, "the player is seen");
            _game.StartShow();
            Assert.AreEqual(DressGame.Mode.ShowIntro, _game.CurrentMode);
            yield return new WaitForSecondsRealtime(1.6f);
            yield return Screenshot("dress_show_roulette.png");   // the theme cards spinning past
            yield return new WaitForSecondsRealtime(2.2f);
            yield return Screenshot("dress_show_theme.png");      // landed on the theme
            yield return WaitFor(() => _game.CurrentMode == DressGame.Mode.ShowDressing, 8f, "dressing time");
            _game.Look.Surprise(new System.Random(3), _game.ShowTheme);
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Screenshot("dress_show_dressing.png");
            _game.StartWalk(ShowPose.Star, ShowPose.Hips, ShowPose.Heart);
            yield return new WaitForSecondsRealtime(1.0f);
            yield return Screenshot("dress_runway_curtains.png");
            yield return WaitFor(() => _game.PoseIndex >= 1 || _game.CurrentMode != DressGame.Mode.ShowWalk, 30f, "the first pose");
            yield return new WaitForSecondsRealtime(0.9f);   // the next pose's card slides in
            yield return Screenshot("dress_runway.png");
            yield return WaitFor(() => _game.CurrentMode == DressGame.Mode.ShowJudges, 60f, "all three poses");
            yield return new WaitForSecondsRealtime(2.6f);
            yield return Screenshot("dress_judges_first.png");    // Mimi's paddle up, her remark
            yield return new WaitForSecondsRealtime(5.8f);
            yield return Screenshot("dress_judges.png");          // all three
            yield return WaitFor(() => _game.CurrentMode == DressGame.Mode.ShowResults, 20f, "the results");
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Screenshot("dress_results.png");
            yield return new WaitForSecondsRealtime(2.2f);
            yield return Screenshot("dress_results_gift.png");    // the first magic fabric out of its gift box

            UnityEngine.Debug.Log($"[Test] theme {_game.ShowTheme}, poses {string.Join(", ", _game.PoseScores)}, stars {_game.ShowStars}");
            foreach (var score in _game.PoseScores) Assert.GreaterOrEqual(score, 0.75f, "every pose was struck and held");
            Assert.GreaterOrEqual(_game.ShowStars, 9, "a themed surprise look with good poses");
            Assert.LessOrEqual(_game.ShowStars, 15);
            Assert.AreEqual(_game.ShowStars, _game.Progress.Stars, "the stars are kept");
            Assert.AreEqual(1, _game.Progress.Shows);
            Assert.IsNotNull(_game.LastPhoto, "a photo on the runway");
            CopyAndDelete(_game.LastPhoto, "dress_runway_photo.png");
        }

        /// <summary>
        /// The judges drawn by the mirror's own camera through their lens (DressJudges, since 2026-11-28) look as they did
        /// through their own overlay camera (the old way, <see cref="DressJudges.OldWay"/>): three frames in a row, the new
        /// way, the old, the new again, once while they rest their hands on the desk and once with Mimi's paddle up. Round
        /// the judges, the pixels that differ between the new way and the old with a pixel's shift allowed (their edges
        /// land up to a pixel apart: the old way's floats 60 km out are ~0.8 px coarse) are hardly more than between the
        /// new way and itself two frames on (their sway, the doll's routine, twinkles). Only one camera draws the new way,
        /// and the camera is the orthographic one again once they've gone. Pictures dress_judges_way_*.png.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Judges_DrawnByTheMirrorsCamera_LookAsThroughTheirOwn()
        {
            var cam = Camera.main;
            Assert.IsNotNull(cam);
            Assert.IsTrue(cam.orthographic, "the mirror's camera before the judges");
            float near = cam.nearClipPlane, far = cam.farClipPlane;
            int cameras = Camera.allCamerasCount;
            // the judges without the show before them (as PerfLab's show=judges on the box)
            typeof(DressGame).GetProperty("PoseScores").SetValue(_game, new[] { 0.8f, 0.8f, 0.8f });
            typeof(DressGame).GetMethod("StartJudges", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(_game, null);
            Assert.AreEqual(DressGame.Mode.ShowJudges, _game.CurrentMode);
            yield return new WaitForSecondsRealtime(0.7f);   // the desk is up, their hands rest on it (Mimi thinks at 0.9 s)
            yield return CompareWays("rest", cameras);
            yield return new WaitForSecondsRealtime(1.6f);   // Mimi's paddle up since 2.0 s
            yield return CompareWays("paddle", cameras);
            yield return WaitFor(() => _game.CurrentMode == DressGame.Mode.ShowResults, 15f, "the results");
            yield return null;
            Assert.IsTrue(cam.orthographic, "the orthographic camera again once the judges have gone");
            Assert.AreEqual(near, cam.nearClipPlane);
            Assert.AreEqual(far, cam.farClipPlane);
            Assert.AreEqual(TransparencySortMode.Default, cam.transparencySortMode);
        }

        IEnumerator CompareWays(string name, int cameras)
        {
            var shots = new Texture2D[3];
            for (int i = 0; i < 3; i++)
            {
                DressJudges.OldWay = i == 1;
                yield return null;   // this frame's Update draws them that way
                yield return new WaitForEndOfFrame();
                shots[i] = ScreenCapture.CaptureScreenshotAsTexture();
                bool old = i == 1;
                Assert.AreEqual(old, Camera.main.orthographic, old ? "the old way: the orthographic camera" : "the new way: through their lens");
                Assert.AreEqual(cameras + (old ? 1 : 0), Camera.allCamerasCount, old ? "the old way: their own camera too" : "the new way: no camera of theirs");
            }
            DressJudges.OldWay = false;
            // round the judges: from above the raised paddles to the desk's top edge, the three of them wide (HUD px)
            float s = Screen.height / 1080f, gui = Screen.width / s;
            var area = new RectInt(Mathf.RoundToInt((gui * 0.5f - 720f) * s), Mathf.RoundToInt((1080f - 855f) * s),
                                   Mathf.RoundToInt(1440f * s), Mathf.RoundToInt(470f * s));
            area.ClampToBounds(new RectInt(0, 0, shots[0].width, shots[0].height));
            var diff = new Texture2D(shots[0].width, shots[0].height, TextureFormat.RGB24, false);
            int strict = Differ(shots[0], shots[1], area, 40, 0, null);
            int ways = Differ(shots[0], shots[1], area, 40, 1, diff), itself = Differ(shots[0], shots[2], area, 40, 1, null);
            int pixels = area.width * area.height;
            UnityEngine.Debug.Log($"[Test] judges ({name}): new against old {ways} px differ by over 40 of 255 with a pixel's shift allowed " +
                                  $"({strict} without), new against itself two frames on {itself} px, of {pixels} px round the judges ({area})");
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures"));
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, $"dress_judges_way_{name}_new.png"), shots[0].EncodeToPNG());
            File.WriteAllBytes(Path.Combine(dir, $"dress_judges_way_{name}_old.png"), shots[1].EncodeToPNG());
            File.WriteAllBytes(Path.Combine(dir, $"dress_judges_way_{name}_diff.png"), diff.EncodeToPNG());
            foreach (var t in shots) Object.Destroy(t);
            Object.Destroy(diff);
            Assert.LessOrEqual(ways, itself + pixels / 250, $"the judges look the same either way ({name})");
        }

        /// <summary>Pixels in <paramref name="area"/> whose colour differs by more than <paramref name="by"/> (of 255, in a
        /// channel) from every pixel within <paramref name="shift"/> of it in the other picture, either way round (0: from the
        /// same pixel); <paramref name="diff"/> gets the differences, 4x.</summary>
        static int Differ(Texture2D a, Texture2D b, RectInt area, int by, int shift, Texture2D diff)
        {
            var pa = a.GetPixels32();
            var pb = b.GetPixels32();
            var pd = diff != null ? new Color32[pa.Length] : null;
            int n = 0, w = a.width, h = a.height;
            for (int y = area.yMin; y < area.yMax; y++)
                for (int x = area.xMin; x < area.xMax; x++)
                {
                    int d = Math.Max(Nearest(pa, pb, w, h, x, y, shift), Nearest(pb, pa, w, h, x, y, shift));
                    if (d > by) n++;
                    if (pd != null)
                    {
                        byte v = (byte)Math.Min(255, d * 4);
                        pd[y * w + x] = new Color32(v, v, v, 255);
                    }
                }
            if (diff != null)
            {
                diff.SetPixels32(pd);
                diff.Apply();
            }
            return n;
        }

        /// <summary>How far pixel (x, y) of <paramref name="p"/> is in colour from the nearest of <paramref name="q"/>'s
        /// within <paramref name="shift"/> of it (the largest channel's difference).</summary>
        static int Nearest(Color32[] p, Color32[] q, int w, int h, int x, int y, int shift)
        {
            var c = p[y * w + x];
            int best = int.MaxValue;
            for (int dy = -shift; dy <= shift; dy++)
                for (int dx = -shift; dx <= shift; dx++)
                {
                    var o = q[Mathf.Clamp(y + dy, 0, h - 1) * w + Mathf.Clamp(x + dx, 0, w - 1)];
                    best = Math.Min(best, Math.Max(Math.Abs(c.r - o.r), Math.Max(Math.Abs(c.g - o.g), Math.Abs(c.b - o.b))));
                }
            return best;
        }

        /// <summary>Nobody in front of the camera: the paper doll wears the outfit; a photo is saved.</summary>
        [UnityTest, Timeout(30000)]
        public IEnumerator Doll_WearsTheOutfit_WhenNobodyIsThere()
        {
            // the title card as the game opens
            typeof(DressGame).GetField("_introUntil", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_game, Time.unscaledTime + 8f);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Screenshot("dress_intro.png");
            typeof(DressGame).GetField("_introUntil", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_game, 0f);
            // a surprise look: the transformation's light rising up the doll, the pieces popping in as it passes
            _game.SurpriseMe();
            yield return new WaitForSecondsRealtime(0.55f);
            yield return Screenshot("dress_transform.png");
            _game.Look.Surprise(new System.Random(11), Theme.Fairy);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.IsTrue(_game.ShowingDoll);
            Assert.IsTrue(_game.Pose.Valid);
            Assert.IsTrue(_game.Outfit.SlotDrawn[(int)Slot.Top] && _game.Outfit.SlotDrawn[(int)Slot.Bottom]);
            yield return Screenshot("dress_doll.png");
            _game.TakePhoto();
            yield return WaitFor(() => File.Exists(_game.LastPhoto), 8f, "the photo saved (encoded on another thread)");
            CopyAndDelete(_game.LastPhoto, "dress_photo.png");
            _game.NextMagic();
            Assert.AreNotEqual(Effect.None, _game.Look.Effect);
            // every magic effect for a moment, for a look (unity/captures/dress_magic_*.png)
            foreach (Effect e in new[] { Effect.Butterflies, Effect.Hearts, Effect.Snow, Effect.Bubbles })
            {
                _game.Look.Effect = e;
                yield return new WaitForSecondsRealtime(2.5f);
                yield return Screenshot($"dress_magic_{e.ToString().ToLowerInvariant()}.png");
            }
        }

        /// <summary>Every item on the doll, six looks (item k of every slot), for a visual check (dress_items_k.png).</summary>
        /// <summary>Every pose of her routine in her own clothes, and her face: glad about something new.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Doll_HerRoutine_AndHerFace()
        {
            yield return WaitFor(() => _game.ShowingDoll && _game.Pose.Valid, 5f, "the doll");
            string Showing(string part)
            {
                string on = null;
                foreach (Transform t in _game.transform.Find("Outfit"))
                    if (t.name.StartsWith("doll." + part) && t.gameObject.activeSelf)
                    {
                        Assert.IsNull(on, $"one pair of eyes and one mouth at a time ({on}, {t.name})");
                        on = t.name;
                    }
                return on;
            }
            for (int i = 0; i < DollPoses.Count; i++)
            {
                _game.DollClock = DollPoses.Middle(i);
                for (float until = Time.realtimeSinceStartup + 0.8f; Time.realtimeSinceStartup < until;) yield return null;
                Assert.IsNotNull(Showing("eyes"), $"her eyes in pose {i}");
                Assert.IsNotNull(Showing("mouth"), $"her mouth in pose {i}");
                yield return Screenshot($"dress_routine_{i:00}.png");
            }
            _game.DollClock = DollPoses.Middle(0);
            _game.Wear(Slot.Top, 0);
            yield return WaitFor(() => Showing("mouth") == "doll.mouth oh", 1f, "her \"oh!\" about something new");
            yield return Screenshot("dress_face_oh.png");
            yield return WaitFor(() => Showing("mouth") == "doll.mouth grin" && Showing("eyes") == "doll.eyes happy", 2f, "her laugh");
            yield return Screenshot("dress_face_happy.png");
            yield return WaitFor(() => Showing("mouth") == "doll.mouth smile", 4f, "her smile again");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator AllItems_OnTheDoll()
        {
            for (int k = 0; k < 6; k++)
            {
                _game.Look.Clear();
                for (int s = 0; s < DressCatalog.SlotCount; s++) _game.Wear((Slot)s, k);
                _game.Look.Effect = Effect.None;
                yield return new WaitForSecondsRealtime(1.2f);
                for (int s = 0; s < DressCatalog.SlotCount; s++)
                    Assert.IsTrue(_game.Outfit.SlotDrawn[s], $"{DressCatalog.Items[s][k].Id} is drawn");
                yield return Screenshot($"dress_items_{k}.png");
            }
            // the same without particles (glints, poofs), to tell what is what
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                var particles = new ParticleSystem.Particle[ps.particleCount];
                ps.GetParticles(particles);
                UnityEngine.Debug.Log($"[Test] {ps.name}: {particles.Length} particles " + string.Join("; ", System.Linq.Enumerable.Select(particles,
                    p => $"at {p.position} size {p.GetCurrentSize3D(ps)} life {p.remainingLifetime:0.00}/{p.startLifetime:0.00}")));
                ps.GetComponent<ParticleSystemRenderer>().enabled = false;
            }
            yield return Screenshot("dress_items_nofx.png");
        }

        /// <summary>The magic fabrics on the doll, one after another, for a visual check (dress_fabric_*.png): their stars and glitter are small round
        /// specks, never blocks.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator MagicFabrics_OnTheDoll()
        {
            _game.Look.Clear();
            foreach (var slot in new[] { Slot.Top, Slot.Bottom, Slot.Hair }) _game.Wear(slot, 0);
            foreach (Finish f in new[] { Finish.Rainbow, Finish.Glitter, Finish.Gold, Finish.Galaxy })
            {
                foreach (var slot in new[] { Slot.Top, Slot.Bottom, Slot.Hair })
                    _game.Look.Shade[(int)slot] = _game.Look.Worn(slot).Colors.Length + (int)f - 1;
                _game.Look.Effect = Effect.None;
                yield return new WaitForSecondsRealtime(0.8f);
                Assert.AreEqual(f, _game.Look.FinishOf(Slot.Bottom));
                yield return Screenshot($"dress_fabric_{f.ToString().ToLowerInvariant()}.png");
            }
        }

        /// <summary>
        /// A real person: a recording of the box's camera with its own poses (tools/motion/clip_replay.py), one look after another, a picture of each
        /// (dress_real_*.png) to judge how the clothes sit. Recordings aren't in git: skipped where there is none (VISHU_CLIP = another one).
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator ARealPerson_WearsTheClothes()
        {
            string clip = Environment.GetEnvironmentVariable("VISHU_CLIP") ?? Path.Combine(Repo, "motion-service-py/sessions/clips/routine-20261101.mjpg");
            if (!File.Exists(clip)) Assert.Ignore("no recording at " + clip);
            string from = Environment.GetEnvironmentVariable("VISHU_FROM") ?? "6";
            int[][] looks =     // the item in each slot (top, bottom, hair, head, face, back, hand; -1 nothing)
            {
                new[] { 0, 0, -1, 0, -1, 0, 0 }, new[] { 1, 1, 0, 2, -1, 1, -1 }, new[] { 2, 2, 5, -1, -1, -1, -1 }, new[] { 3, 3, -1, -1, 4, 3, -1 },
                new[] { 4, 5, 2, 1, -1, 4, 1 }, new[] { 5, 4, 1, 3, 0, 2, 5 }, new[] { 1, 3, 3, 5, 2, -1, 2 }, new[] { 3, 4, 4, 4, -1, 5, 3 },
            };
            Run($"\"{Path.Combine(Repo, "tools/motion/clip_replay.py")}\" \"{clip}\" --from {from} --port {MotionPort} --video-control-port {ControlPort}");
            var doll = typeof(DressGame).GetField("_doll", BindingFlags.NonPublic | BindingFlags.Instance);
            yield return WaitFor(() => !(bool)doll.GetValue(_game), 25f, "the person in the recording to be seen");
            yield return new WaitForSeconds(1.5f);
            for (int k = 0; k < looks.Length; k++)
            {
                for (int s = 0; s < looks[k].Length; s++)
                    if (_game.Look.Item[s] != looks[k][s]) _game.Wear((Slot)s, looks[k][s]);
                yield return new WaitForSeconds(1.6f);
                yield return Screenshot($"dress_real_{k}a.png");
                yield return new WaitForSeconds(1.1f);
                yield return Screenshot($"dress_real_{k}b.png");
            }
        }

        static string Repo => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));

        void Start(string script, bool once) =>
            Run($"fake_sender.py --script {script} --port {MotionPort} --video-control-port {ControlPort}{(once ? " --once" : "")}");

        void Run(string arguments)
        {
            string serviceDir = Path.Combine(Repo, "motion-service-py"), python = Path.Combine(serviceDir, ".venv/Scripts/python.exe");
            Assume.That(File.Exists(python), $"Python venv not found at {python}");
            _sender = Process.Start(new ProcessStartInfo(python, arguments) { WorkingDirectory = serviceDir, UseShellExecute = false, CreateNoWindow = true });
        }

        static IEnumerator WaitFor(Func<bool> condition, float seconds, string what)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), $"timed out waiting for {what}");
        }

        static void CopyAndDelete(string photo, string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures"));
            Directory.CreateDirectory(dir);
            File.Copy(photo, Path.Combine(dir, name), true);
            File.Delete(photo);   // don't leave test pictures in the gallery
        }

        static IEnumerator Screenshot(string name)
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures"));
            Directory.CreateDirectory(dir);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));
            yield return null;
            yield return null;
        }
    }
}
