using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using MoveIt.Motion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MoveIt.Games.Paint.Tests
{
    /// <summary>
    /// Pikturo! end to end: motion-service-py/fake_sender.py plays it (scripts paint, paint2, paint_page) -> UDP -> the
    /// Paint scene. The scripted hands aim at HUD points of a 1920x1080 screen (the paper at x 432..1488, y 160..952);
    /// the tests look at the same points of the paper, whatever shape the Game view has. Screenshots go to
    /// unity/captures/ for a visual check.
    /// </summary>
    public class PaintGameTests
    {
        const int MotionPort = 5012, VideoPort = 5016, ControlPort = 5017;
        const int Blue = 6;

        Process _sender;
        PaintGame _game;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            PlayerPrefs.DeleteKey("paint.way");          // every test starts with brush strokes, right-handed
            PlayerPrefs.DeleteKey("paint.way2");
            PlayerPrefs.DeleteKey("paint.rightHanded");
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1920, 1080, "TV");   // the pictures as the TV shows them
#endif
            CameraFeed.VideoPort = VideoPort;
            CameraFeed.ControlPort = ControlPort;
            SceneManager.LoadScene("Paint");
            yield return null;
            yield return null;
            _game = Object.FindAnyObjectByType<PaintGame>();
            Assert.IsNotNull(_game, "Paint scene has no PaintGame");

            // listen on a test port (a real camera service may be running on 5005), and ignore the mouse
            var motion = MotionSystem.Instance;
            motion.enabled = false;
            typeof(MotionSystem).GetField("port", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(motion, MotionPort);
            motion.enabled = true;
            typeof(BodyHands).GetField("mouseFallback", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(BodyHands.Instance, false);
            // every stroke's samples, for tools/motion/paint_bench/strokes.sh
            PaintGame.StrokeDone = (rec, way, shaped) => System.IO.File.AppendAllText("../captures/paint_samples.txt", System.FormattableString.Invariant($"{shaped.Kind}|") +
                string.Join(" ", System.Linq.Enumerable.Range(0, rec.Points.Count).Select(i => System.FormattableString.Invariant($"{rec.Points[i].x:0.0},{rec.Points[i].y:0.0},{rec.Times[i]:0.0000}"))) + "\n");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_sender != null && !_sender.HasExited) _sender.Kill();
            _sender?.Dispose();
            _sender = null;
            if (MotionSystem.Instance != null) Object.Destroy(MotionSystem.Instance.gameObject);   // survives scene loads
            PaintGame.StrokeDone = null;
            CameraFeed.VideoPort = 5006;
            CameraFeed.ControlPort = 5007;
            PlayerPrefs.DeleteKey("paint.way");
            PlayerPrefs.DeleteKey("paint.way2");
            PlayerPrefs.DeleteKey("paint.rightHanded");
            yield return null;
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator BrushStrokes_TheDefault_TheCircleSettlesRound_TheLineStraight()
        {
            Assert.AreEqual(PaintGame.Mode.Paper, _game.CurrentMode);
            Assert.AreEqual(PaintWay.Strokes, _game.Way, "brush strokes are the default");
            yield return RunFakePlayer("paint", "paint_howto_strokes.png");
            yield return Screenshot("paint_strokes.png");

            Assert.AreEqual(Blue, _game.ColorIndex, "holding the right hand on the blue pot picks it");
            UnityEngine.Debug.Log($"[Test] settled as: {string.Join(", ", _game.SettledKinds)}");
            CollectionAssert.AreEqual(new[] { StrokeKind.Circle, StrokeKind.Line }, _game.SettledKinds,
                "the scripted circle settles as a circle, its line as a line (and the stops before them are no dabs)");
            var px = _game.Canvas.ReadPixels();
            AssertCircleAndLine(px);
            // the ways up and down leave nothing, as the easy way
            Assert.IsFalse(PaintedNear(px, 1214, 800, 14), "raising the hand to the circle's start must not paint");
            Assert.IsFalse(PaintedNear(px, 1424, 838, 14), "moving to the colour pot must not paint");
            Assert.IsFalse(PaintedNear(px, 933, 700, 14), "raising the hand to the line's start must not paint");
            Assert.IsFalse(PaintedNear(px, 924, 900, 14), "dropping the arm after the line must not leave a tail");

            // round: along rays from its middle the paint's middle is on one circle (the scripted hand wobbles 10-20 px)
            var ring = new List<Vector2>();
            for (int a = 0; a < 360; a += 10)
            {
                var dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                float first = -1f, last = -1f;
                for (float r = 70f; r <= 240f; r += 1f)
                {
                    var hud = new Vector2(1050f, 520f) + dir * r;
                    if (!PaintedAt(px, hud.x, hud.y)) continue;
                    if (first < 0f) first = r;
                    last = r;
                }
                if (first > 0f) ring.Add(new Vector2(1050f, 520f) + dir * ((first + last) * 0.5f));
            }
            Assert.GreaterOrEqual(ring.Count, 34, "the circle is painted all the way round");
            float roundness = CircleResidual(ring);
            UnityEngine.Debug.Log($"[Test] the settled circle's paint is {roundness:0.0} px (RMS) off a perfect circle");
            Assert.Less(roundness, 3f, "the circle came out round");

            // straight: the line's middle at each height is on one straight line
            var line = new List<Vector2>();
            for (float y = 380f; y <= 660f; y += 10f)
            {
                float first = -1f, last = -1f;
                for (float x = 620f; x <= 780f; x += 1f)
                {
                    if (!PaintedAt(px, x, y)) continue;
                    if (first < 0f) first = x;
                    last = x;
                }
                if (first > 0f) line.Add(new Vector2((first + last) * 0.5f, y));
            }
            Assert.GreaterOrEqual(line.Count, 26, "the line is painted all the way down");
            float straightness = LineResidual(line);
            UnityEngine.Debug.Log($"[Test] the settled line's paint is {straightness:0.0} px (RMS) off a straight line");
            Assert.Less(straightness, 2f, "the line came out straight");
        }

        bool PaintedAt(Color32[] px, float hudX, float hudY)
        {
            var c = _game.Canvas;
            var at = C(hudX, hudY);
            int x = Mathf.Clamp((int)at.x, 0, c.Width - 1), y = Mathf.Clamp((int)at.y, 0, c.Height - 1);
            return px[y * c.Width + x].a > 128;
        }

        /// <summary>How far points are from the best circle through them (RMS, their units): Kasa's fit.</summary>
        static float CircleResidual(List<Vector2> pts)
        {
            Vector2 m = Vector2.zero;
            foreach (var p in pts) m += p;
            m /= pts.Count;
            double sxx = 0, sxy = 0, syy = 0, sxz = 0, syz = 0, sz = 0;
            foreach (var p in pts)
            {
                double x = p.x - m.x, y = p.y - m.y, z = x * x + y * y;
                sxx += x * x; sxy += x * y; syy += y * y; sxz += x * z; syz += y * z; sz += z;
            }
            // 2 cx x + 2 cy y + k = z, with the sums about the mean (sx = sy = 0)
            double det = sxx * syy - sxy * sxy;
            double cx = (sxz * syy - syz * sxy) / det / 2, cy = (sxx * syz - sxy * sxz) / det / 2;
            double r = System.Math.Sqrt(sz / pts.Count + cx * cx + cy * cy);
            double sum = 0;
            foreach (var p in pts)
            {
                double d = System.Math.Sqrt((p.x - m.x - cx) * (p.x - m.x - cx) + (p.y - m.y - cy) * (p.y - m.y - cy)) - r;
                sum += d * d;
            }
            return (float)System.Math.Sqrt(sum / pts.Count);
        }

        /// <summary>How far points are from the best line x = a + b y through them (RMS).</summary>
        static float LineResidual(List<Vector2> pts)
        {
            double my = 0, mx = 0;
            foreach (var p in pts) { mx += p.x; my += p.y; }
            mx /= pts.Count;
            my /= pts.Count;
            double syy = 0, sxy = 0;
            foreach (var p in pts) { syy += (p.y - my) * (p.y - my); sxy += (p.x - mx) * (p.y - my); }
            double b = sxy / syy, sum = 0;
            foreach (var p in pts)
            {
                double d = p.x - (mx + b * (p.y - my));
                sum += d * d;
            }
            return (float)System.Math.Sqrt(sum / pts.Count);
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator TheEasyWay_RaiseAHandAndItPaints_LowerItAndItStops()
        {
            Assert.AreEqual(PaintGame.Mode.Paper, _game.CurrentMode);
            _game.SetWay(PaintWay.Easy);
            Assert.AreEqual(PaintWay.Easy, _game.Way, "the easy way (free: exactly where the hand goes) is still there");
            Assert.AreEqual(0, _game.ColorIndex);
            yield return RunFakePlayer("paint");
            yield return Screenshot("paint_easy.png");

            Assert.AreEqual(Blue, _game.ColorIndex, "holding the right hand on the blue pot picks it");
            var px = _game.Canvas.ReadPixels();
            int painted = 0;
            foreach (var p in px) if (p.a > 32) painted++;
            UnityEngine.Debug.Log($"[Test] painted pixels: {painted}, strokes {_game.StrokeCount}");
            Assert.Greater(painted, 30000, "a circle and a line at brush size M");
            AssertCircleAndLine(px);
            Assert.AreEqual(2, _game.StrokeCount, "two strokes: one per time the hand came up and stopped");
            // the hand travels up from the hip to each start point and back down: none of that may leave a line
            Assert.IsFalse(PaintedNear(px, 1214, 800, 14), "raising the hand to the circle's start must not paint");
            Assert.IsFalse(PaintedNear(px, 1424, 838, 14), "moving to the colour pot (across the paper's corner) must not paint");
            Assert.IsFalse(PaintedNear(px, 933, 700, 14), "raising the hand to the line's start must not paint");
            Assert.IsFalse(PaintedNear(px, 924, 900, 14), "dropping the arm after the line must not leave a tail");
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator TwoHands_OneHandPaints_TheOtherIsTheSwitch()
        {
            _game.SetWay(PaintWay.TwoHands);
            Assert.IsTrue(_game.RightHanded, "the script paints with the right hand");
            yield return RunFakePlayer("paint2");
            yield return Screenshot("paint_two_hands.png");

            Assert.AreEqual(Blue, _game.ColorIndex);
            var px = _game.Canvas.ReadPixels();
            AssertCircleAndLine(px);
            Assert.AreEqual(2, _game.StrokeCount, "two strokes: one per time the switch went up");
            Assert.IsFalse(PaintedNear(px, 1214, 800, 14), "raising the hand to its start point must not paint");
            Assert.IsFalse(PaintedNear(px, 1424, 838, 14), "moving to the colour pot must not paint");
            Assert.IsFalse(PaintedNear(px, 933, 700, 14), "moving to the line's start with the switch down must not paint");
            Assert.IsFalse(PaintedNear(px, 524, 527, 14), "the switch hand itself never paints");
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator BrushStrokesTwoHands_TheRightHandDraws_TheLeftIsTheSwitch_TheStrokesSettleClean()
        {
            // the user's way (2026-11-21): only the right hand draws, the left hand raised lets it, lowered stops it; each
            // stroke settles like brush strokes'
            _game.SetWay(PaintWay.StrokesTwoHands);
            Assert.IsTrue(_game.Shaped && _game.Switched);
            Assert.IsTrue(_game.RightHanded, "the script paints with the right hand");
            yield return RunFakePlayer("paint2", "paint_howto_strokes_two.png");
            yield return Screenshot("paint_strokes_two_hands.png");

            Assert.AreEqual(Blue, _game.ColorIndex);
            UnityEngine.Debug.Log($"[Test] settled as: {string.Join(", ", _game.SettledKinds)}");
            CollectionAssert.AreEqual(new[] { StrokeKind.Circle, StrokeKind.Line }, _game.SettledKinds,
                "one stroke per time the switch went up: the circle settles as a circle, the line as a line");
            var px = _game.Canvas.ReadPixels();
            AssertCircleAndLine(px);
            Assert.IsFalse(PaintedNear(px, 1214, 800, 14), "raising the hand to its start point must not paint");
            Assert.IsFalse(PaintedNear(px, 1424, 838, 14), "moving to the colour pot must not paint");
            Assert.IsFalse(PaintedNear(px, 933, 700, 14), "moving to the line's start with the switch down must not paint");
            Assert.IsFalse(PaintedNear(px, 524, 527, 14), "the switch hand itself never paints");
        }

        /// <summary>The scripts' circle (centre 1050, 520, radius 150) and line (x 700, y 330 -> 700), in blue.</summary>
        void AssertCircleAndLine(Color32[] px)
        {
            Assert.IsTrue(PaintedNear(px, 900, 520), "left side of the circle");
            Assert.IsTrue(PaintedNear(px, 1050, 370), "top of the circle");
            Assert.IsTrue(PaintedNear(px, 1050, 670), "bottom of the circle");
            Assert.IsTrue(PaintedNear(px, 1200, 520), "right side of the circle, where it starts and ends");
            Assert.IsFalse(PaintedNear(px, 1050, 520, 60), "...and nothing in its middle: it is a circle");
            Assert.IsTrue(PaintedNear(px, 700, 520), "the line painted at the new spot");
            Assert.IsTrue(PaintedNear(px, 700, 350), "...from its top");
            Assert.IsTrue(PaintedNear(px, 700, 680), "...to its bottom");
            Assert.IsTrue(IsBlue(px, 900, 520), "painted in the colour that was picked");
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator CameraMode_ShowsTheCameraPictureAndPaintsOverIt()
        {
            _game.SetMode(PaintGame.Mode.Camera);
            yield return RunFakePlayer("paint");
            yield return Screenshot("paint_camera.png");

            var feed = _game.Feed;
            Assert.IsNotNull(feed, "camera mode asks for the camera picture");
            Assert.Greater(feed.FramesReceived, 100, "frames arrive while the mode is on");
            Assert.AreEqual(640, feed.Width);
            Assert.AreEqual(360, feed.Height);
            UnityEngine.Debug.Log($"[Test] camera feed {feed.Fps:0} fps, decode {feed.DecodeMs:0.0} ms, crop {_game.CameraCrop}");
            // framed on the player: from 0.75 torso lengths below the hips to 1.15 above the shoulders
            Assert.Less(_game.CameraCrop.height, 0.8f, "the picture is zoomed in on the player");
            Assert.Greater(_game.CameraCrop.height, 0.4f);
            Assert.AreEqual(Blue, _game.ColorIndex, "the colour pots hang on the player's picture, within the same reach");
            Assert.AreEqual(2, _game.StrokeCount);
            Assert.Greater(_game.Canvas.CountPainted(), 5000, "the player painted over the camera picture");

            _game.SetMode(PaintGame.Mode.Paper);
            yield return null;
            Assert.IsNull(_game.Feed, "leaving camera mode stops the camera picture");
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator AColouringPage_ThePaintStaysInsideTheLines_AndTheAreaFillsUp()
        {
            _game.ShowPage(0);
            yield return null;
            var page = _game.Regions;
            Assert.IsNotNull(page, "the dino page has areas");
            int volcano = page.At(C(1338, 750).x, C(1338, 750).y), sky = page.At(C(1436, 715).x, C(1436, 715).y);
            Assert.AreNotEqual(volcano, sky);
            Assert.IsTrue(page.Counts(volcano), "the volcano counts toward the finished picture");
            Assert.IsFalse(page.Counts(sky), "the sky behind everything doesn't");
            UnityEngine.Debug.Log($"[Test] dino page: {page.Count} areas, {page.CountedTotal} to colour, volcano {page.Area(volcano)} px");

            yield return RunFakePlayer("paint_page");
            yield return Screenshot("paint_page.png");

            var px = _game.Canvas.ReadPixels();
            Assert.IsTrue(page.Done(volcano), $"rubbed to and fro across the volcano: it is done (coverage {page.Coverage(volcano):0.00})");
            Assert.IsTrue(PaintedNear(px, 1338, 750, 4), "the volcano is coloured where the hand rubbed");
            Assert.IsTrue(PaintedNear(px, 1338, 612, 3), "...and at its top, where the hand never was: it filled itself up");
            Assert.IsFalse(PaintedNear(px, 1436, 715, 5), "the hand went 24 px over the volcano's right edge: no paint in the sky");
            Assert.IsFalse(PaintedNear(px, 1240, 715, 5), "...nor over its left edge");
            Assert.Less(page.Coverage(sky), 0.01f);
            Assert.AreEqual(1, page.CountedDone);
            Assert.AreEqual(0, _game.PicturesFinished, "one area of ten: the picture isn't finished yet");
        }

        /// <summary>
        /// Every tool once, on the dino colouring page, for a visual check (unity/captures/paint_tools.png): the bucket,
        /// then one stroke per brush in the sky, the rainbow with symmetry on. Saves a photo, then finishes the picture
        /// with the bucket ("Bravo!", paint_bravo.png), and a look at the dark sheet with the glowing brushes.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator EveryTool_OnTheDinoPage_APhoto_AndAFinishedPicture()
        {
            _game.StayOpen = true;
            _game.ShowPage(0);
            yield return new WaitForSecondsRealtime(0.8f);   // the tools slide in
            Assert.AreEqual(0, _game.PageIndex, "first colouring page");
            var page = _game.Regions;
            var canvas = _game.Canvas;
            Vector2 S(float sx, float sy) => new Vector2(sx * canvas.Width, sy * canvas.Height);

            _game.SelectColor(4);
            _game.BucketAt(C(910, 720));     // the dino
            _game.SelectColor(9);
            _game.BucketAt(C(1338, 750));    // the volcano
            canvas.Flush();
            var px = canvas.ReadPixels();
            Assert.IsTrue(PaintedNear(px, 910, 720, 3), "the dino's body is filled");
            Assert.IsTrue(PaintedNear(px, 1080, 500, 3), "...all of it: its head too");
            Assert.IsFalse(PaintedNear(px, 910, 300, 5), "...but the fill doesn't leak into the sky");
            Assert.AreEqual(2, page.CountedDone);

            var tools = new[]
            {
                (PaintTool.Marker, BrushShape.Round, 0), (PaintTool.Rainbow, BrushShape.Round, 1), (PaintTool.Spray, BrushShape.Round, 5),
                (PaintTool.Neon, BrushShape.Round, 7), (PaintTool.Glitter, BrushShape.Round, 8), (PaintTool.Stamp, BrushShape.Star, 2),
                (PaintTool.Stamp, BrushShape.Heart, 8), (PaintTool.Stamp, BrushShape.Footprint, 10), (PaintTool.Eraser, BrushShape.Round, 0),
            };
            for (int i = 0; i < tools.Length; i++)
            {
                var (tool, shape, color) = tools[i];
                var s = new BrushSettings { Tool = tool, StampShape = shape, Color = PaintGame.Palette[color], Size = 30f, Mirror = tool == PaintTool.Rainbow };
                var stroke = new BrushStroke(i);
                float y = 0.67f - i * 0.03f;
                // the eraser rubs down across the lines above it
                var from = tool == PaintTool.Eraser ? S(0.12f, 0.69f) : S(0.04f, y);
                stroke.Begin(canvas, s, from);
                for (int k = 1; k <= 24; k++)
                {
                    float t = k / 24f;
                    var p = tool == PaintTool.Eraser ? Vector2.Lerp(S(0.12f, 0.69f), S(0.12f, 0.5f), t)
                                                     : S(0.04f + 0.3f * t, y + 0.012f * Mathf.Sin(t * Mathf.PI * 2f));
                    stroke.MoveTo(canvas, s, p, 1f / 30f);
                }
                stroke.End(canvas, s);
            }
            canvas.Flush();
            yield return null;
            yield return Screenshot("paint_tools.png");

            _game.SavePhoto();
            yield return PhotoDone();
            UnityEngine.Debug.Log($"[Test] photo {_game.LastPhoto} ({new FileInfo(_game.LastPhoto).Length / 1024} KB)");
            File.Copy(_game.LastPhoto, Path.GetFullPath(Path.Combine(Application.dataPath, "../../captures/paint_photo.png")), true);
            File.Delete(_game.LastPhoto);   // don't leave test pictures in the gallery

            // the rest of the picture with the bucket: when every area that counts is done, it is finished
            Assert.AreEqual(0, _game.PicturesFinished);
            for (int id = 1; id <= page.Count; id++)
            {
                if (!page.Counts(id) || page.Done(id)) continue;
                _game.SelectColor(id % PaintGame.Palette.Length);
                _game.BucketAt(page.Middle(id));
            }
            Assert.IsTrue(page.Finished);
            Assert.AreEqual(1, _game.PicturesFinished, "every area that counts is coloured: the picture is finished");
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Screenshot("paint_bravo.png");

            // undo takes the last area back: not finished any more
            _game.Undo();
            Assert.IsFalse(page.Finished, "undo brings back what was coloured, too");

            // the next sheets: every page keeps its painting; after the pages comes the dark sheet
            for (int i = 0; i < _game.PageCount; i++) _game.NextPage();
            Assert.IsTrue(_game.DarkPaper);
            Assert.IsNull(_game.Regions, "a blank sheet has no areas");
            Assert.AreEqual(0, _game.Canvas.CountPainted(), "the dark sheet is empty: the dino's paint stayed on its page");
            var glow = new[] { (PaintTool.Neon, 5), (PaintTool.Glitter, 2), (PaintTool.Marker, 11), (PaintTool.Rainbow, 0), (PaintTool.Neon, 8) };
            for (int i = 0; i < glow.Length; i++)
            {
                var s = new BrushSettings { Tool = glow[i].Item1, Color = PaintGame.Palette[glow[i].Item2], Size = 30f, StampShape = BrushShape.Star };
                var stroke = new BrushStroke(20 + i);
                stroke.Begin(_game.Canvas, s, S(0.12f, 0.82f - i * 0.15f));
                for (int k = 1; k <= 40; k++)
                {
                    float t = k / 40f;
                    stroke.MoveTo(_game.Canvas, s, S(0.12f + 0.76f * t, 0.82f - i * 0.15f + 0.05f * Mathf.Sin(t * Mathf.PI * 3f)), 1f / 30f);
                }
                stroke.End(_game.Canvas, s);
            }
            _game.Canvas.Flush();
            yield return new WaitForSecondsRealtime(4f);   // ("Bravo!" is over)
            yield return Screenshot("paint_dark.png");
            _game.NextPage();
            _game.NextPage();
            Assert.AreEqual(0, _game.PageIndex, "round again: the dino page");
            Assert.Greater(_game.Canvas.CountPainted(), 100000, "...with its painting, as it was left");
        }

        /// <summary>
        /// Every tool as a hand uses it (brush strokes: each stroke settles, then is painted in), with and without symmetry, every size; each one undone.
        /// The tools are chosen the way the buttons do it.
        /// </summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator EveryTool_AsAHandUsesIt_AndUndo([Values(PaintWay.Strokes, PaintWay.Easy)] PaintWay way)
        {
            _game.StayOpen = true;
            _game.SetWay(way);
            yield return new WaitForSecondsRealtime(0.6f);
            var wave = new List<Vector2>();
            for (int i = 0; i <= 60; i++) wave.Add(new Vector2(500f + i * 6.5f, 560f + 70f * Mathf.Sin(i * 0.21f)));
            _game.SelectColor(Blue);
            foreach (PaintTool tool in System.Enum.GetValues(typeof(PaintTool)))
            {
                if (tool == PaintTool.Fill || tool == PaintTool.Eraser) continue;
                _game.SelectTool(tool);
                foreach (bool mirror in new[] { false, true })
                {
                    if (_game.Mirror != mirror) _game.ToggleSymmetry();
                    _game.DrawAlong(wave);
                    yield return new WaitForSecondsRealtime(0.45f);
                    var px = _game.Canvas.ReadPixels();
                    Assert.IsTrue(PaintedNear(px, wave[20].x, wave[20].y, 30), $"{tool} painted along the stroke");
                    Assert.AreEqual(mirror, PaintedNear(px, 1920f - wave[20].x, wave[20].y, 30), $"{tool}: the other side only with symmetry");
                    _game.Undo();
                    yield return null;
                    Assert.AreEqual(0, _game.Canvas.CountPainted(), $"{tool}: one undo takes the stroke away");
                }
            }
            if (_game.Mirror) _game.ToggleSymmetry();

            // the eraser takes away, a colour picked after it paints again; the sizes differ; the bucket fills what a stroke closes in
            _game.SelectTool(PaintTool.Marker);
            var painted = new List<int>();
            for (int size = 0; size < 3; size++)
            {
                _game.NextSize();
                _game.DrawAlong(wave);
                yield return new WaitForSecondsRealtime(0.45f);
                painted.Add(_game.Canvas.CountPainted());
                if (size < 2) _game.Undo();
            }
            UnityEngine.Debug.Log($"[Test] {way}: painted by size (from {_game.SizeIndex}): {string.Join(", ", painted)}");
            Assert.Greater(Mathf.Max(painted[0], Mathf.Max(painted[1], painted[2])), 2.2f * Mathf.Min(painted[0], Mathf.Min(painted[1], painted[2])));
            int before = _game.Canvas.CountPainted();
            _game.SelectTool(PaintTool.Eraser);
            _game.DrawAlong(wave);
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.Less(_game.Canvas.CountPainted(), 0.35f * before, "the eraser takes the paint away");
            _game.SelectColor(0);
            Assert.AreEqual(PaintTool.Marker, _game.Tool, "a colour picked after the eraser means paint with it");
            _game.Clear();
            Assert.AreEqual(0, _game.Canvas.CountPainted());
            var ring = new List<Vector2>();
            for (int i = 0; i <= 48; i++) ring.Add(new Vector2(960f + 160f * Mathf.Cos(i * Mathf.PI / 24f), 540f + 160f * Mathf.Sin(i * Mathf.PI / 24f)));
            _game.DrawAlong(ring);
            yield return new WaitForSecondsRealtime(0.6f);
            int outline = _game.Canvas.CountPainted();
            _game.SelectTool(PaintTool.Fill);
            _game.DrawAlong(new[] { new Vector2(960f, 540f) });
            yield return null;
            int filled = _game.Canvas.CountPainted();
            Assert.Greater(filled, outline + 50000, "the bucket fills the circle");
            Assert.Less(filled, 110000, "...and nothing outside it");
            _game.SelectTool(PaintTool.Marker);
        }

        /// <summary>Nobody there: the character writes the name, nothing of it stays on the paper; somebody comes: the tools slide in, it goes to its corner.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator NobodyThere_TheCharacterWritesTheName_SomebodyComes_ThePaperIsEmpty()
        {
            Assert.IsTrue(_game.TitleShows, "nobody there, nothing painted");
            yield return new WaitForSecondsRealtime(3.2f);
            yield return Screenshot("paint_title_writing.png");
            yield return new WaitForSecondsRealtime(7f);
            yield return Screenshot("paint_title.png");
            _game.StayOpen = true;
            yield return new WaitForSecondsRealtime(1.6f);
            Assert.IsFalse(_game.TitleShows);
            yield return Screenshot("paint_ready.png");
            Assert.AreEqual(0, _game.Canvas.CountPainted(), "the name was never part of the picture");

            // a photo flies to the wall
            _game.SelectColor(4);
            _game.DrawAlong(new[] { new Vector2(600f, 700f), new Vector2(960f, 300f), new Vector2(1300f, 700f), new Vector2(600f, 700f) });
            yield return new WaitForSecondsRealtime(0.7f);
            _game.SavePhoto();
            yield return new WaitForSecondsRealtime(0.55f);
            yield return Screenshot("paint_photo_flies.png");
            yield return new WaitForSecondsRealtime(1f);
            yield return Screenshot("paint_photo_hangs.png");
            yield return PhotoDone();
            File.Delete(_game.LastPhoto);
        }

        IEnumerator PhotoDone()
        {
            float until = Time.realtimeSinceStartup + 10f;
            while (_game.PhotoSaving && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(File.Exists(_game.LastPhoto), "the photo is saved on the box");
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>A HUD point of the scripts' 1920x1080 screen (paper x 432..1488, y 160..952) as a canvas point.</summary>
        Vector2 C(float hudX, float hudY)
        {
            var c = _game.Canvas;
            if (_game.CurrentMode == PaintGame.Mode.Paper)
                return new Vector2((hudX - 432f) / 1056f * c.Width, (1f - (hudY - 160f) / 792f) * c.Height);
            return new Vector2(hudX / 1920f * c.Width, (1f - hudY / 1080f) * c.Height);
        }

        bool PaintedNear(Color32[] px, float hudX, float hudY, int radius = 22)
        {
            var c = _game.Canvas;
            var at = C(hudX, hudY);
            int cx = (int)at.x, cy = (int)at.y;
            for (int y = Mathf.Max(0, cy - radius); y <= Mathf.Min(c.Height - 1, cy + radius); y++)
            for (int x = Mathf.Max(0, cx - radius); x <= Mathf.Min(c.Width - 1, cx + radius); x++)
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius && px[y * c.Width + x].a > 64) return true;
            return false;
        }

        bool IsBlue(Color32[] px, float hudX, float hudY, int radius = 22)
        {
            var c = _game.Canvas;
            var at = C(hudX, hudY);
            int cx = (int)at.x, cy = (int)at.y;
            for (int y = cy - radius; y <= cy + radius; y++)
            for (int x = cx - radius; x <= cx + radius; x++)
            {
                var p = px[Mathf.Clamp(y, 0, c.Height - 1) * c.Width + Mathf.Clamp(x, 0, c.Width - 1)];
                if (p.a > 200) return p.b > 200 && p.r < 120;
            }
            return false;
        }

        /// <param name="howTo">A picture of the character showing what to do, before the player's first stroke.</param>
        /// <summary>The TV remote: arrows for colours and tools, OK held for the next way to paint (a tap isn't enough), and a left-hander's hand.</summary>
        [UnityTest, Timeout(30000)]
        public IEnumerator TheRemote_ColoursToolsAndWays_AndTheOtherHand()
        {
#if UNITY_EDITOR
            var editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            var background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var real = new List<InputDevice>();   // (somebody typing in another window isn't the remote)
            foreach (var device in InputSystem.devices)
                if (device is Keyboard && device.enabled) real.Add(device);
            foreach (var device in real) InputSystem.DisableDevice(device);
            var remote = InputSystem.AddDevice<Keyboard>("Test remote");
            IEnumerator Press(Key key, float seconds = 0f)
            {
                InputSystem.QueueStateEvent(remote, new KeyboardState(key));
                yield return null;
                if (seconds > 0f) yield return new WaitForSecondsRealtime(seconds);
                InputSystem.QueueStateEvent(remote, new KeyboardState());
                yield return null;
            }
            try
            {
                int colour = _game.ColorIndex;
                yield return Press(Key.RightArrow);
                Assert.AreEqual(colour + 1, _game.ColorIndex, "right: the next colour");
                Assert.IsTrue(_game.Someone, "a key wakes the tools up");
                yield return Press(Key.LeftArrow);
                yield return Press(Key.LeftArrow);
                Assert.AreEqual(PaintGame.Palette.Length - 1, _game.ColorIndex, "left goes round to the last one");
                var tool = _game.Tool;
                yield return Press(Key.DownArrow);
                Assert.AreNotEqual(tool, _game.Tool, "down: the next tool");
                yield return Press(Key.UpArrow);
                Assert.AreEqual(tool, _game.Tool, "up: back");

                yield return Press(Key.Enter, 0.3f);
                Assert.AreEqual(PaintWay.Strokes, _game.Way, "a tap on OK changes nothing");
                foreach (var way in new[] { PaintWay.StrokesTwoHands, PaintWay.Easy, PaintWay.TwoHands, PaintWay.Strokes })
                {
                    yield return Press(Key.Enter, 1.3f);
                    Assert.AreEqual(way, _game.Way, "OK held: the next way, once a press");
                }

                _game.SetWay(PaintWay.StrokesTwoHands);
                Assert.IsTrue(_game.RightHanded);
                yield return Press(Key.H);
                Assert.IsFalse(_game.RightHanded, "the left hand paints now");
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Screenshot("paint_left_handed.png");
                yield return Press(Key.H);
                Assert.IsTrue(_game.RightHanded);
            }
            finally
            {
                InputSystem.RemoveDevice(remote);
                foreach (var device in real) InputSystem.EnableDevice(device);
                InputSystem.settings.backgroundBehavior = background;
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
#endif
            }
        }

        /// <summary>
        /// A real person drawing: a recording of the box's camera with its own poses (tools/motion/clip_replay.py), on the paper and on the camera's picture, a
        /// picture every few seconds (paint_real_*.png) to judge the hand and the strokes by. Recordings aren't in git: skipped unless PAINT_CLIP (the .mjpg) and
        /// PAINT_POSES (the .jsonl) say where one is; PAINT_FROM = from which second.
        /// </summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator ARealPerson_Draws([Values(PaintGame.Mode.Paper, PaintGame.Mode.Camera)] PaintGame.Mode mode)
        {
            string clip = Environment.GetEnvironmentVariable("PAINT_CLIP"), poses = Environment.GetEnvironmentVariable("PAINT_POSES");
            if (!File.Exists(clip) || !File.Exists(poses)) Assert.Ignore("no recording: set PAINT_CLIP and PAINT_POSES");
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "../../..")), dir = Path.Combine(repo, "motion-service-py");
            _game.SetMode(mode);
            _sender = Process.Start(new ProcessStartInfo(Path.Combine(dir, ".venv/Scripts/python.exe"),
                $"\"{Path.Combine(repo, "tools/motion/clip_replay.py")}\" \"{clip}\" --poses \"{poses}\" --from {Environment.GetEnvironmentVariable("PAINT_FROM") ?? "4"} --port {MotionPort} --video-control-port {ControlPort}")
            {
                WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true,
            });
            float deadline = Time.realtimeSinceStartup + 25f;
            while (!_game.Someone && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(_game.Someone, "the person in the recording is seen");
            for (int i = 0; i < 9; i++)
            {
                yield return new WaitForSecondsRealtime(4.5f);
                yield return Screenshot($"paint_real_{mode.ToString().ToLowerInvariant()}_{i}.png");
            }
            Assert.Greater(_game.StrokeCount, 0, "they drew something");
        }

        IEnumerator RunFakePlayer(string script, string howTo = null)
        {
            string serviceDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../motion-service-py"));
            string python = Path.Combine(serviceDir, ".venv/Scripts/python.exe");
            Assume.That(File.Exists(python), $"Python venv not found at {python}");
            _sender = Process.Start(new ProcessStartInfo(python,
                $"fake_sender.py --script {script} --port {MotionPort} --video-control-port {ControlPort} --once")
            {
                WorkingDirectory = serviceDir,
                UseShellExecute = false,
                CreateNoWindow = true,
            });
            float deadline = Time.realtimeSinceStartup + 40f;
            if (howTo != null)
            {
                while (!_game.Someone && Time.realtimeSinceStartup < deadline) yield return null;
                yield return new WaitForSecondsRealtime(1.5f);
                while (Mathf.Abs(Mathf.Repeat(Time.unscaledTime, 3.2f) - 1.6f) > 0.1f) yield return null;
                yield return Screenshot(howTo);
            }
            while (!_sender.HasExited && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(_sender.HasExited, $"fake_sender.py --script {script} did not finish in time");
            yield return new WaitForSecondsRealtime(1.4f);   // the last wet paint dries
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
