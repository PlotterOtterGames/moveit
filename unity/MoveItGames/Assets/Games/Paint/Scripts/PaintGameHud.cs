using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;

namespace MoveIt.Games.Paint
{
    /// <summary>
    /// Pikturo!'s screen (2026-12-24, in Vishu!'s plain manner: paper, one dark ink, one blue): two strips, the tools and the pots of paint as little
    /// things one could pick up (art/paint/things.py), a row of round buttons, the name in the corner. No card explains anything: the character shows it
    /// (PaintGame.Room.cs), and one short line at the bottom says it when somebody has to do something. All of it one <see cref="HudBatch"/> draw from
    /// tools/paint/hud_art.py's sheet; the stamps' shapes are the batch's second texture (<see cref="PaintArt.BrushAtlas"/>).
    /// </summary>
    public sealed partial class PaintGame
    {
        static readonly Color Ink = Hex("#4B3A49"), PaperTint = Hex("#FBF5EE"), Blue = Hex("#3C7DD2"), BlueWash = Hex("#DCE9FA"), Coral = Hex("#F0654F"), Sun = Hex("#F4BC45");

        HudBatch _hud;
        Dictionary<string, Rect> _ui;
        Vector2 _uvPx;

        bool MakeHud()
        {
            if (_hud != null) return true;
            if (uiSheet == null || uiJson == null) return false;
            _ui = SheetOf(uiJson);
            _uvPx = new Vector2(1f / uiSheet.width, 1f / uiSheet.height);
            _hud = new HudBatch(uiSheet, PaintArt.BrushAtlas);
            return true;
        }

        [System.Serializable]
        sealed class SheetJson
        {
            public int[] size;
            public SpriteJson[] sprites;
        }

        [System.Serializable]
        sealed class SpriteJson
        {
            public string name;
            public int[] rect;
        }

        /// <summary>The sheet by name: uv rectangles (0..1, y up), half a pixel in from each edge.</summary>
        static Dictionary<string, Rect> SheetOf(TextAsset json)
        {
            var map = new Dictionary<string, Rect>();
            var data = JsonUtility.FromJson<SheetJson>(json.text);
            if (data?.sprites == null || data.size == null || data.size.Length < 2) return map;
            float w = data.size[0], h = data.size[1];
            foreach (var s in data.sprites)
            {
                if (s.rect == null || s.rect.Length < 4) continue;
                float x = (s.rect[0] + 0.5f) / w, top = s.rect[1] + 0.5f, width = (s.rect[2] - 1f) / w, height = s.rect[3] - 1f;
                map[s.name] = new Rect(x, 1f - (top + height) / h, width, height / h);
            }
            return map;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;   // nothing here takes input: only the repaint draws
            float w = GameHud.Begin();
            if (!MakeHud()) return;
            _hud.Clear();
            DrawScreen(w);
            _hud.Draw(GUI.matrix);
        }

        void DrawScreen(float w)
        {
            if (Mirror) DrawSymmetryAxis();
            DrawPops();
            DrawGlints();
            float away = 1f - Mathf.SmoothStep(0f, 1f, _in);   // nobody there: the strips are off the screen
            if (away < 1f)
            {
                DrawTools(new Vector2(-away * (_toolBar.xMax + 40f), 0f));
                DrawColors(new Vector2(away * (w - _colorBar.xMin + 40f), 0f));
                DrawTop(new Vector2(0f, -away * (_topBar.yMax + 40f)));
                DrawProgress(w, 1f - away);
            }
            // the name in the corner, unless the character is writing it on the paper (camera mode has the child's head up there)
            if (CurrentMode == Mode.Paper && _nameStroke < 0) Pic("logo", Wide(new Vector2(w * 0.5f - 790f, 80f), 290f, "logo"), Color.white.WithAlpha(1f - away));
            if (Time.unscaledTime < _celebrateUntil) DrawCelebration();
            foreach (var hand in _hands) DrawCursor(hand);
            DrawNotice(w);
            if (_flash > 0f) Pic("white", new Rect(-10f, -10f, w + 20f, GameHud.Height + 20f), _flashColor.WithAlpha(Mathf.Clamp01(_flash) * 0.85f));
        }

        // ---------------------------------------------------------------------------------------------- pieces

        /// <summary>A picture from the sheet, turned <paramref name="degrees"/> about its middle.</summary>
        void Pic(string name, Rect r, Color tint, float degrees = 0f)
        {
            if (tint.a > 0f && _ui.TryGetValue(name, out var uv)) _hud.Image(r, uv, tint, degrees);
        }

        /// <summary>A sheet picture stretched over <paramref name="r"/> in nine pieces: its round corners <paramref name="corner"/> on the screen.</summary>
        void Nine(string name, Rect r, Color tint, float corner)
        {
            if (tint.a <= 0f || !_ui.TryGetValue(name, out var uv)) return;
            corner = Mathf.Min(corner, Mathf.Min(r.width, r.height) * 0.5f);
            _hud.Nine(r, corner, uv, new Vector2(uv.width * 0.5f - 1.5f * _uvPx.x, uv.height * 0.5f - 1.5f * _uvPx.y), tint, fromSheet: true);
        }

        void Words(Rect r, string text, int size, Color colour, TextAnchor anchor = TextAnchor.MiddleCenter, float grow = 1f)
        {
            if (!string.IsNullOrEmpty(text)) SportHud.Text(_hud, r, text, size, colour, anchor, 0f, grow: grow);
        }

        /// <summary>A stamp's shape.</summary>
        void Shape(BrushShape shape, Vector2 c, float size, Color tint) => _hud.Picture(Around(c, size), PaintArt.ShapeUv(shape), tint, true, 0f, c);

        /// <summary>A sheet picture <paramref name="width"/> wide in its own proportions.</summary>
        Rect Wide(Vector2 c, float width, string name) =>
            _ui.TryGetValue(name, out var uv) ? Around(c, width, width * uv.height * uiSheet.height / (uv.width * uiSheet.width)) : Around(c, width);

        static Rect Around(Vector2 c, float size) => new Rect(c.x - size / 2f, c.y - size / 2f, size, size);
        static Rect Around(Vector2 c, float w, float h) => new Rect(c.x - w / 2f, c.y - h / 2f, w, h);

        float Progress(Button b) => Mathf.Max(Progress(_left, b), Progress(_right, b));
        float Progress(Hand hand, Button b) => hand.Hover == b ? DwellProgress(hand) : 0f;
        bool Touched(Button b) => _left.Hover == b || _right.Hover == b;

        /// <summary>A hand resting on a button: a line closing round it.</summary>
        void Dwell(Vector2 c, float radius, float progress)
        {
            if (progress <= 0f) return;
            const int Dots = 40;
            for (int i = 0; i <= progress * Dots; i++)
            {
                float a = -Mathf.PI / 2f + i * Mathf.PI * 2f / Dots;
                Pic("dot", Around(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, 12f), Blue);
            }
        }

        // ---------------------------------------------------------------------------------------------- the tools

        static string PictureOf(PaintTool tool) => tool switch
        {
            PaintTool.Marker => "t_brush", PaintTool.Rainbow => "t_rainbow", PaintTool.Spray => "t_spray", PaintTool.Neon => "t_neon",
            PaintTool.Glitter => "t_glitter", PaintTool.Stamp => "t_stamp", PaintTool.Eraser => "t_eraser", _ => "t_bucket",
        };

        /// <summary>One of the rendered things with the paint on it in <paramref name="paint"/>.</summary>
        void Thing(string name, Rect r, Color paint, float alpha = 1f, float degrees = 0f)
        {
            Pic(name, r, Color.white.WithAlpha(alpha), degrees);
            Pic(name + "_paint", r, paint.WithAlpha(alpha), degrees);
        }

        void DrawTools(Vector2 off)
        {
            float k = _scale / ReferenceScale;
            Nine("strip", Moved(_toolBar, off), Color.white, 44f * k);
            var paint = Palette[ColorIndex];
            foreach (var b in _buttons)
            {
                if (b.Kind != ButtonKind.Tool) continue;
                var tool = (PaintTool)b.Index;
                bool chosen = Tool == tool, touched = Touched(b);
                var c = b.Rect.center + off;
                if (chosen)
                {
                    Pic("disc", Around(c, 112f * k), BlueWash);
                    Pic("ring", Around(c, 118f * k), Blue);
                }
                float size = (chosen ? 112f : touched ? 108f : 98f) * k;
                float turn = chosen ? Mathf.Sin(Time.unscaledTime * 2.2f) * 4f : 0f;
                if (tool == PaintTool.Stamp)   // the stamp and what it stamps now
                {
                    Thing("t_stamp", Around(c + new Vector2(-13f * k, -6f * k), size * 0.92f), paint, 1f, turn);
                    Shape(StampShape, c + new Vector2(29f, 24f) * k, 40f * k, paint);
                }
                else Thing(PictureOf(tool), Around(c, size), paint, 1f, turn);
                Dwell(c, 60f * k, Progress(b));
            }
        }

        static Rect Moved(Rect r, Vector2 by) => new Rect(r.position + by, r.size);

        // ---------------------------------------------------------------------------------------------- the paints

        void DrawColors(Vector2 off)
        {
            float k = _scale / ReferenceScale;
            Nine("strip", Moved(_colorBar, off), Color.white, 44f * k);
            foreach (var b in _buttons)
            {
                if (b.Kind != ButtonKind.Color) continue;
                bool chosen = ColorIndex == b.Index;
                var c = b.Rect.center + off;
                if (chosen) Pic("ring", Around(c, 104f * k), Blue);
                Thing("t_pot", Around(c, (chosen || Touched(b) ? 90f : 84f) * k), Palette[b.Index]);
                Dwell(c, 52f * k, Progress(b));
            }
        }

        // ---------------------------------------------------------------------------------------------- the buttons

        void DrawTop(Vector2 off)
        {
            float k = _scale / ReferenceScale;
            foreach (var b in _buttons)
            {
                if (b.Kind == ButtonKind.Tool || b.Kind == ButtonKind.Color) continue;
                var c = new Vector2(b.Rect.center.x, b.Rect.y + 51f * k) + off;
                bool on = b.Kind == ButtonKind.Symmetry && Mirror;
                bool faint = b.Kind == ButtonKind.Undo && Canvas.UndoCount == 0 && _settling.Count == 0;
                float d = (Touched(b) ? 88f : 82f) * k;
                Pic("shadow", Around(c + new Vector2(0f, 5f * k), d * 1.13f), Color.white.WithAlpha(0.42f));
                Pic("disc", Around(c, d), on ? Blue : PaperTint);
                var sign = (on ? PaperTint : Ink).WithAlpha(faint ? 0.35f : 1f);
                string label;
                switch (b.Kind)
                {
                    case ButtonKind.Undo: Sign("i_undo"); label = PaintStrings.Undo; break;
                    case ButtonKind.Clear: Sign("i_clear"); label = PaintStrings.Clear; break;
                    case ButtonKind.Page:
                        Sign("i_pages");
                        label = PageIndex < 0 ? PaintStrings.Page : $"{PaintStrings.Page} {PageIndex + 1}/{PageCount}";
                        break;
                    case ButtonKind.Size:   // the brush's own dot, as thick as it paints
                        Pic("dot", Around(c, Mathf.Min(Sizes[SizeIndex] * 1.08f * k, d * 0.74f)), Palette[ColorIndex] == Color.white ? Ink : Palette[ColorIndex]);
                        label = PaintStrings.Size;
                        break;
                    case ButtonKind.Symmetry: Sign("i_mirror"); label = PaintStrings.Symmetry; break;
                    case ButtonKind.Mode:
                        Sign(CurrentMode == Mode.Paper ? "i_me" : "i_paper");
                        label = CurrentMode == Mode.Paper ? PaintStrings.CameraMode : PaintStrings.PaperMode;
                        break;
                    case ButtonKind.Photo: Sign("i_photo"); label = PaintStrings.Photo; break;
                    default:
                        var r = Around(c, d * 0.54f);
                        Pic("i_hand", RightHanded ? r : new Rect(r.xMax, r.y, -r.width, r.height), sign);
                        label = PaintStrings.HandButton(RightHanded);
                        break;
                }
                void Sign(string icon) => Pic(icon, Around(c, d * 0.54f), sign);
                Dwell(c, d * 0.56f + 4f, Progress(b));
                int size = Mathf.Max(14, Mathf.RoundToInt(17f * k));
                float lw = SportHud.Width(label, size) + 26f * k;
                var tag = Around(c + new Vector2(0f, 58f * k), lw, 32f * k);
                Nine("tag", tag, Color.white, 16f * k);
                Words(tag, label, size, Ink);
            }
        }

        // ---------------------------------------------------------------------------------------------- on the paper

        /// <summary>Symmetry on: a dotted line down the middle of the sheet (what is painted on one side appears on the other).</summary>
        void DrawSymmetryAxis()
        {
            float x = _paper.center.x;
            for (float y = _paper.yMin + 16f; y < _paper.yMax - 10f; y += 24f) Pic("dot", Around(new Vector2(x, y), 8f), Blue.WithAlpha(0.55f));
        }

        /// <summary>A colouring page: how many of its areas are coloured, under the sheet's corner.</summary>
        void DrawProgress(float w, float alpha)
        {
            var page = Regions;
            if (page == null || page.CountedTotal == 0) return;
            int done = page.CountedDone, total = page.CountedTotal;
            var r = Around(new Vector2(_paper.xMax - 84f, 1040f), 168f, 54f);
            Nine("tag", r, Color.white.WithAlpha(alpha), 27f);
            Pic("star", Around(new Vector2(r.x + 36f, r.center.y), 36f), (done > 0 ? Sun : Ink.WithAlpha(0.25f)).WithAlpha(done > 0 ? alpha : 0.25f * alpha));
            Words(new Rect(r.x + 62f, r.y, r.width - 76f, r.height), $"{done} / {total}", 26, Ink.WithAlpha(alpha));
        }

        /// <summary>An area of the page filled up, or a stroke became a shape: a ring opens there, with stars.</summary>
        void DrawPops()
        {
            float now = Time.unscaledTime;
            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                float t = (now - _pops[i].Start) / 0.7f;
                if (t >= 1f)
                {
                    _pops.RemoveAt(i);
                    continue;
                }
                if (t < 0f) continue;   // (a settling stroke's pop waits for the stroke)
                float ease = 1f - (1f - t) * (1f - t);
                Pic("ring", Around(_pops[i].At, 40f + 150f * ease), Color.white.WithAlpha(1f - t));
                for (int s = 0; s < 5; s++)
                {
                    float a = s * Mathf.PI * 0.4f + 0.6f;
                    var p = _pops[i].At + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (30f + 80f * ease);
                    Pic("star", Around(p, 32f * (1f - 0.4f * t)), Sun.WithAlpha(1f - t), t * 90f);
                }
            }
        }

        /// <summary>A stroke that just settled twinkles here and there.</summary>
        void DrawGlints()
        {
            float now = Time.unscaledTime;
            for (int i = _glints.Count - 1; i >= 0; i--)
            {
                var g = _glints[i];
                float t = (now - g.Start) / 0.55f;
                if (t >= 1f)
                {
                    _glints.RemoveAt(i);
                    continue;
                }
                if (t < 0f) continue;
                float size = g.Size * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * (_scale / ReferenceScale);
                Pic("sparkle", Around(g.At, size), g.Color.WithAlpha(1f - t * t), t * 45f);
            }
        }

        /// <summary>
        /// A hand on the screen. Over the paper: the tool it holds, its tip where it paints (see-through while the brush is up, then a ring as wide as the
        /// stroke shows where it would start). Over the buttons: a pointer, drawn to the middle of the one it rests on. Two hands: the other hand is a
        /// round sign, blue while it lets the brush paint.
        /// </summary>
        void DrawCursor(Hand hand)
        {
            var pen = hand.Pen;
            if (!hand.CursorVisible || !pen.Visible) return;
            var g = hand.Cursor;
            float k = _scale / ReferenceScale;
            if (hand.Hover != null || InsidePaper(g) < 0f)
            {
                if (hand.Hover != null)
                {
                    var r = hand.Hover.Rect;
                    bool top = hand.Hover.Kind != ButtonKind.Tool && hand.Hover.Kind != ButtonKind.Color;
                    g = Vector2.Lerp(g, top ? new Vector2(r.center.x, r.y + 51f * k) : r.center, 0.6f * Mathf.SmoothStep(0f, 1f, hand.Pull));
                }
                Pic("shadow", Around(g + new Vector2(0f, 3f), 46f), Color.white.WithAlpha(0.8f));
                Pic("disc", Around(g, 38f), Color.white);
                Pic("dot", Around(g, 22f), Blue);
                return;
            }
            if (Switched && hand != BrushHand)
            {
                Pic("shadow", Around(g + new Vector2(0f, 4f), 74f), Color.white.WithAlpha(0.6f));
                Pic("disc", Around(g, 64f), SwitchOn ? Blue : PaperTint);
                var r = Around(g, 38f);
                Pic("i_hand", hand == _left ? new Rect(r.xMax, r.y, -r.width, r.height) : r, SwitchOn ? PaperTint : Ink);
                return;
            }
            bool down = pen.State == PenState.Painting;
            var colour = Tool == PaintTool.Rainbow ? Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime * 0.4f, 1f), 0.75f, 1f) : Palette[ColorIndex];
            float brush = Mathf.Max(16f, BrushHudSize * (Tool == PaintTool.Eraser ? 2f : 1f)), alpha = down ? 1f : 0.72f;
            if (Tool == PaintTool.Stamp) Shape(StampShape, g, brush * 1.7f, colour.WithAlpha(down ? 0.35f : 0.7f));
            else if (!down || Tool == PaintTool.Eraser)
            {
                Pic("ring", Around(g, brush + 14f), Color.white.WithAlpha(0.9f));
                Pic("ring", Around(g, brush + 8f), (Tool == PaintTool.Eraser ? Ink : colour).WithAlpha(alpha));
            }
            // where a tool's tip is in its picture (from its middle, in its own size)
            var (name, tip, size) = Tool switch
            {
                PaintTool.Neon => ("t_neon", new Vector2(-0.37f, 0.37f), 128f), PaintTool.Spray => ("t_spray", new Vector2(-0.34f, -0.34f), 128f),
                PaintTool.Glitter => ("t_glitter", new Vector2(-0.40f, -0.24f), 118f), PaintTool.Stamp => ("t_stamp", new Vector2(-0.10f, 0.52f), 112f),
                PaintTool.Eraser => ("t_eraser", new Vector2(-0.36f, 0.20f), 112f), PaintTool.Fill => ("t_bucket", new Vector2(-0.42f, 0.10f), 118f),
                _ => ("t_cursor", new Vector2(-0.445f, 0.445f), 150f),
            };
            Thing(name, Around(g - tip * size * k, size * k), colour, alpha);
        }

        // ---------------------------------------------------------------------------------------------- what it says

        /// <summary>The picture is finished: confetti over the sheet, "Bravo!" (the character jumps for joy beside it, the tools make room: the picture is what one looks at).</summary>
        void DrawCelebration()
        {
            float t = CelebrateSeconds - (_celebrateUntil - Time.unscaledTime), out_ = Mathf.Clamp01((CelebrateSeconds - t) / 0.4f);
            for (int i = 0; i < 70; i++)
            {
                // each piece falls on its own, from above the sheet (a fixed pattern: no state to keep)
                float seed = i * 12.9898f;
                float x = _paper.xMin + Mathf.Repeat(Mathf.Sin(seed) * 43758.5f, 1f) * _paper.width;
                float speed = 240f + 200f * Mathf.Repeat(Mathf.Sin(seed * 1.7f) * 2371.3f, 1f);
                float y = _paper.yMin - 60f - 500f * Mathf.Repeat(Mathf.Sin(seed * 2.3f) * 951.7f, 1f) + speed * t;
                if (y < _paper.yMin - 20f || y > _paper.yMax) continue;
                float size = 20f + 10f * Mathf.Repeat(i * 0.37f, 1f), flat = Mathf.Abs(Mathf.Cos(t * 6f + i));
                Pic("bit", Around(new Vector2(x + Mathf.Sin(t * 4f + i) * 16f, y), size, size * (0.35f + 0.65f * flat)), Palette[i % 9].WithAlpha(out_), t * 150f + i * 37f);
            }
            float pop = t < 0.3f ? Mathf.SmoothStep(0.4f, 1.12f, t / 0.3f) : Mathf.Lerp(1.12f, 1f, Mathf.Clamp01((t - 0.3f) / 0.15f));
            var c = new Vector2(_paper.center.x, CurrentMode == Mode.Paper ? 78f : 150f);   // (over the sheet, where the buttons were)
            Nine("blue", Around(c, 400f * pop, 124f * pop), Color.white.WithAlpha(out_), 62f * pop);
            Words(Around(c, 400f, 124f), PaintStrings.Bravo, 66, PaperTint.WithAlpha(out_), grow: pop);
        }

        /// <summary>The one line at the bottom: what somebody has to do now, or what just happened. Usually nothing.</summary>
        void DrawNotice(float w)
        {
            float now = Time.unscaledTime;
            if (_okHeld > 0.15f)   // OK held on the remote: the next way to paint, coming
            {
                Notice(w, PaintStrings.WayName(NextWay), "i_ok", 1f, Mathf.Clamp01(_okHeld / WayHoldSeconds));
                return;
            }
            if (now < _toastUntil)
            {
                Notice(w, _toast, null, Mathf.Clamp01((_toastUntil - now) / 0.3f));
                return;
            }
            var motion = MotionSystem.Instance;
            bool camera = motion != null && motion.IsConnected, anyCursor = false;
            foreach (var h in _hands) anyCursor |= h.CursorVisible;
            if (now < _celebrateUntil) return;
            if (!Someone) Notice(w, camera || !Application.isEditor ? PaintStrings.StepIn : PaintStrings.MouseHelp);
            else if (CurrentMode == Mode.Camera && (_feed == null || !_feed.IsLive)) Notice(w, PaintStrings.WaitingCamera);
            else if (!camera || motion.ActiveBody == null || now - _arrivedAt < 1.2f) return;
            else if (!Switched)
            {
                if (!anyCursor && (StrokeCount == 0 || now - _lastPaintAt > 6f)) Notice(w, PaintStrings.RaiseAHand, "i_hand");
            }
            else if (StrokeCount < 3 && !SwitchOn)
                Notice(w, BrushHand.CursorVisible ? PaintStrings.RaiseToPaint(RightHanded) : PaintStrings.RaiseBrush(RightHanded), "i_hand");
        }

        void Notice(float w, string text, string icon = null, float alpha = 1f, float progress = -1f)
        {
            if (string.IsNullOrEmpty(text)) return;
            int size = text.Length > 46 ? 24 : 30;
            float tw = SportHud.Width(text, size), ih = icon != null ? 52f : 0f;
            var r = Around(new Vector2(w * 0.5f, 1034f), Mathf.Min(tw + ih + 74f, w - 60f), 68f);
            Nine("tag", r, Color.white.WithAlpha(alpha), 34f);
            if (icon != null) Pic(icon, Around(new Vector2(r.x + 52f, r.center.y), 40f), Blue.WithAlpha(alpha));
            Words(new Rect(r.x + ih, r.y - (progress >= 0f ? 4f : 0f), r.width - ih, r.height), text, size, Ink.WithAlpha(alpha));
            if (progress >= 0f) Nine("blue", new Rect(r.x + 38f, r.yMax - 17f, Mathf.Max(10f, (r.width - 76f) * progress), 9f), Color.white, 4.5f);
        }
    }
}
