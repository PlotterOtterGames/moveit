using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;

namespace MoveIt.Games.Paint
{
    /// <summary>
    /// Pikturo!'s screen (2026-11-20 overhaul: "a complete polish, ready to be a production game, not a game made by an
    /// AI"): a children's art studio. Behind the paper (world quads, paper mode) a sky-blue wall in the morning sun with
    /// the children's own paintings on strings and a table along the bottom (studio.png), and a wooden drawing board the
    /// paper lies on (board.png). In front (one <see cref="HudBatch"/> draw from tools/paint/art.py's paint_ui sheet): the
    /// tools in a wooden caddy (a real brush whose bristles carry the colour, a rainbow brush, a spray can, a neon
    /// marker, a glitter jar, a stamp, an eraser, a paint bucket), the colours as dollops of paint on an artist's
    /// palette, the buttons as enamel badges on a shelf, two clips holding the paper, the hands as little paintbrushes,
    /// a how-to card with a painter whose arm goes up, the "Bravo!" ribbon. Camera mode keeps the furniture, see-through.
    /// </summary>
    public sealed partial class PaintGame
    {
        enum HudPass { All, Pictures, Words }

        static readonly Color Ink = new Color(0.23f, 0.15f, 0.28f);
        static readonly Color InkMuted = new Color(0.42f, 0.36f, 0.48f);
        static readonly Color Cream = new Color(1f, 0.965f, 0.9f);
        static readonly Color Sun = new Color(1f, 0.79f, 0.24f);
        static readonly Color Coral = new Color(1f, 0.35f, 0.31f);

        HudPass _pass;
        HudBatch _hud;
        Dictionary<string, Rect> _ui;
        Vector2 _uvPx;
        GUIStyle _stampStyle;

        bool MakeHud()
        {
            if (_hud != null) return true;
            if (uiSheet == null || uiJson == null) return false;
            _ui = SheetOf(uiJson);
            _uvPx = new Vector2(1f / uiSheet.width, 1f / uiSheet.height);
            _hud = new HudBatch(uiSheet, uiSheet);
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

        /// <summary>tools/paint/art.py's sheet by name: uv rectangles (0..1, y up), half a pixel in from each edge.</summary>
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
            _pass = HudPass.Pictures;
            DrawScreen(w);
            _hud.Draw(GUI.matrix);
            _pass = HudPass.Words;
            DrawScreen(w);
            _pass = HudPass.All;
        }

        void DrawScreen(float w)
        {
            bool camera = CurrentMode == Mode.Camera;
            float now = Time.unscaledTime;
            if (camera && (_feed == null || !_feed.IsLive))
                Words(new Rect(0, 470, w, 80), PaintStrings.WaitingCamera, 40, Color.white, TextAnchor.MiddleCenter, 3f);

            DrawTools(camera);
            DrawPalette(camera);
            // the clips under the shelf: over it, their wire loops sat on the "Clear" and "Camera" buttons' labels
            if (!camera) DrawClips();
            DrawShelf(camera);
            if (!camera) DrawMirrorFrame();
            if (Mirror) DrawSymmetryAxis();
            DrawProgress();
            DrawPops();
            DrawGlints();
            foreach (var hand in _hands) DrawCursor(hand);

            if (now < _celebrateUntil) DrawCelebration(w);
            else if (now < _introUntil) DrawIntro();
            if (now < _toastUntil) DrawPill(_toast, w);
            else DrawStatus(w);
            DrawWay();
            if (_flash > 0f) Nine("panel", new Rect(-40f, -40f, w + 80f, GameHud.Height + 80f), _flashColor.WithAlpha(Mathf.Clamp01(_flash) * 0.85f), 30f, 30f);
        }

        // ---------------------------------------------------------------------------------------------- pieces

        /// <summary>A picture from the sheet, turned <paramref name="degrees"/> about its middle.</summary>
        void Pic(string name, Rect r, Color tint, float degrees = 0f)
        {
            if (_pass != HudPass.Pictures || !_ui.TryGetValue(name, out var uv)) return;
            _hud.Image(r, uv, tint, degrees);
        }

        /// <summary>A sheet picture stretched over <paramref name="r"/> in nine pieces (corners <paramref name="corner"/> on
        /// the screen, <paramref name="texCorner"/> pixels of the picture).</summary>
        void Nine(string name, Rect r, Color tint, float corner, float texCorner)
        {
            if (_pass != HudPass.Pictures || !_ui.TryGetValue(name, out var uv)) return;
            corner = Mathf.Min(corner, Mathf.Min(r.width, r.height) * 0.5f);
            _hud.Nine(r, corner, uv, new Vector2(texCorner * _uvPx.x, texCorner * _uvPx.y), tint);
        }

        /// <summary>Words into the batch (dark on the studio's light things: no outline), or IMGUI's for words the batch
        /// can't draw.</summary>
        void Words(Rect r, string text, int size, Color colour, TextAnchor anchor = TextAnchor.MiddleCenter, float outline = 0f,
                   bool imgui = false, float grow = 1f)
        {
            if (string.IsNullOrEmpty(text)) return;
            imgui |= text.IndexOf('←') >= 0 || text.IndexOf('↑') >= 0 || text.IndexOf('★') >= 0;
            if (_pass == HudPass.Pictures && !imgui) SportHud.Text(_hud, r, text, size, colour, anchor, outline, grow: grow);
            else if (_pass == HudPass.Words && imgui) SportHud.Text(r, text, Mathf.RoundToInt(size * grow), colour, anchor, outline);
        }

        static Rect Around(Vector2 c, float size) => new Rect(c.x - size / 2f, c.y - size / 2f, size, size);
        static Rect Around(Vector2 c, float w, float h) => new Rect(c.x - w / 2f, c.y - h / 2f, w, h);
        static Rect Grow(Rect r, float x, float y) => new Rect(r.x - x, r.y - y, r.width + 2f * x, r.height + 2f * y);

        float Progress(Button b) => Mathf.Max(Progress(_left, b), Progress(_right, b));
        float Progress(Hand hand, Button b) => hand.Hover == b ? DwellProgress(hand) : 0f;

        /// <summary>A hand resting on a button: twelve beads round it light up one by one.</summary>
        void Beads(Vector2 c, float radius, float progress, Color colour)
        {
            if (progress <= 0f) return;
            for (int i = 0; i < 12; i++)
            {
                float a = -Mathf.PI / 2f + i * Mathf.PI / 6f;
                bool lit = progress * 12f > i;
                var at = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                Pic("dot", Around(at, lit ? 16f : 9f), lit ? colour : Color.white.WithAlpha(0.6f));
            }
        }

        // ---------------------------------------------------------------------------------------------- the tools

        /// <summary>The caddy: a slot for each tool, the tool lying in it; the chosen one lifted out a little.</summary>
        void DrawTools(bool camera)
        {
            float k = _scale / ReferenceScale;
            Nine("tray", Grow(_toolBar, 14f * k, 16f * k), Color.white.WithAlpha(camera ? 0.9f : 1f), 44f * k, 70f);
            var paint = Palette[ColorIndex];
            float t = Time.unscaledTime;
            foreach (var b in _buttons)
            {
                if (b.Kind != ButtonKind.Tool) continue;
                var tool = (PaintTool)b.Index;
                bool chosen = Tool == tool;
                var r = b.Rect;
                Pic("slot", Grow(r, -4f * k, -4f * k), Color.white);
                float size = r.width * (chosen ? 1.5f : 1.28f);
                var c = r.center + (chosen ? new Vector2(0f, -0.06f * r.height + Mathf.Sin(t * 3f) * 2.5f * k) : Vector2.zero);
                float turn = chosen ? -6f + Mathf.Sin(t * 2.2f) * 3f : 0f;
                if (chosen) Pic("glow", Around(r.center, r.width * 1.5f), new Color(1f, 0.92f, 0.55f, 0.85f));
                var at = Around(c, size);
                switch (tool)
                {
                    case PaintTool.Marker:
                        Pic("tool_brush", at, Color.white, turn);
                        Pic("tool_brush_tint", at, paint, turn);
                        break;
                    case PaintTool.Rainbow: Pic("tool_rainbow", at, Color.white, turn); break;
                    case PaintTool.Spray:
                        Pic("tool_spray_tint", at, paint, turn);
                        Pic("tool_spray", at, Color.white, turn);
                        break;
                    case PaintTool.Neon:
                        Pic("tool_neon_tint", at, Color.Lerp(paint, Color.white, 0.25f), turn);
                        Pic("tool_neon", at, Color.white, turn);
                        break;
                    case PaintTool.Glitter:
                        Pic("tool_glitter_tint", at, Color.Lerp(paint, Color.white, 0.35f), turn);
                        Pic("tool_glitter", at, Color.white, turn);
                        break;
                    case PaintTool.Stamp:
                        Pic("tool_stamp", Around(c + new Vector2(-0.1f * r.width, 0f), size * 0.86f), Color.white, turn);
                        DrawStampPrint(Around(c + new Vector2(0.28f * r.width, 0.24f * r.height), r.width * 0.42f), paint);
                        break;
                    case PaintTool.Eraser: Pic("tool_eraser", at, Color.white, turn); break;
                    case PaintTool.Fill:
                        Pic("tool_bucket", at, Color.white, turn);
                        Pic("tool_bucket_tint", at, paint, turn);
                        break;
                }
                Beads(r.center, r.width * 0.56f, Progress(b), Sun);
            }
        }

        /// <summary>The stamp tool's print: the shape it stamps now (from the brush atlas: IMGUI, one draw).</summary>
        void DrawStampPrint(Rect r, Color colour)
        {
            if (_pass != HudPass.Words) return;
            var old = GUI.color;
            GUI.color = HudBatch.Tint(colour);   // the colour the batch's paint shows (IMGUI's tint is pale on the box)
            GUI.DrawTextureWithTexCoords(r, PaintArt.BrushAtlas, PaintArt.ShapeUv(StampShape));
            GUI.color = old;
        }

        // ---------------------------------------------------------------------------------------------- the palette

        /// <summary>The colours: dollops of paint on a wooden palette; the chosen one bigger in a white ring.</summary>
        void DrawPalette(bool camera)
        {
            float k = _scale / ReferenceScale;
            var bar = _colorBar;
            // (its thumb hole above the paints)
            var board = new Rect(bar.x - 34f * k, bar.y - 118f * k, bar.width + 68f * k, bar.height + 160f * k);
            Pic("palette", board, Color.white.WithAlpha(camera ? 0.92f : 1f));
            float t = Time.unscaledTime;
            foreach (var b in _buttons)
            {
                if (b.Kind != ButtonKind.Color) continue;
                bool chosen = ColorIndex == b.Index;
                var r = b.Rect;
                float size = r.width * (chosen ? 1.22f + 0.03f * Mathf.Sin(t * 4f) : 1.04f);
                var c = r.center;
                var colour = Palette[b.Index];
                if (chosen) Pic("ring", Around(c, size * 1.32f), Color.white);
                Pic("blob", Around(c + new Vector2(3f, 5f) * k, size), new Color(0.2f, 0.1f, 0.05f, 0.25f));   // its shadow
                Pic("blob", Around(c, size), colour);
                Pic("blob_shine", Around(c, size), Color.white);
                Beads(c, r.width * 0.62f, Progress(b), Color.white);
            }
        }

        // ---------------------------------------------------------------------------------------------- the shelf

        /// <summary>The buttons along the top: enamel badges on a wooden shelf, each with its picture and its name.</summary>
        void DrawShelf(bool camera)
        {
            float k = _scale / ReferenceScale;
            var shelf = Grow(_topBar, 10f * k, 6f * k);
            shelf.height += 8f * k;
            Nine("rail", shelf, Color.white.WithAlpha(camera ? 0.9f : 1f), 40f * k, 52f);
            foreach (var b in _buttons)
            {
                if (b.Kind == ButtonKind.Tool || b.Kind == ButtonKind.Color) continue;
                var r = b.Rect;
                bool on = b.Kind == ButtonKind.Symmetry && Mirror || b.Kind == ButtonKind.Page && PageIndex >= 0;
                float d = Mathf.Min(r.width, r.height) * 0.7f;
                var c = new Vector2(r.center.x, r.y + d * 0.56f);
                float p = Progress(b);
                if (p > 0f) d *= 1f + 0.06f * p;
                Pic("badge", Around(c + new Vector2(2f, 4f) * k, d), new Color(0.2f, 0.1f, 0.05f, 0.3f));
                Pic("badge", Around(c, d), on ? Sun : Cream);
                string icon = b.Kind switch
                {
                    ButtonKind.Undo => "icon_undo",
                    ButtonKind.Clear => "icon_clear",
                    ButtonKind.Page => "icon_pages",
                    ButtonKind.Size => "icon_size",
                    ButtonKind.Symmetry => "icon_mirror",
                    ButtonKind.Mode => CurrentMode == Mode.Paper ? "icon_camera" : "icon_paper",
                    ButtonKind.Photo => "icon_photo",
                    _ => "icon_hand",
                };
                var ir = Around(c, d * 0.66f);
                if (b.Kind == ButtonKind.Hand && !RightHanded) ir = new Rect(ir.xMax, ir.y, -ir.width, ir.height);   // a left hand
                if (b.Kind == ButtonKind.Size)
                {
                    // the size it paints now: the brush's own dot
                    float dot = Mathf.Lerp(14f, 40f, SizeIndex / 2f) * k;
                    Pic("dot", Around(c, dot), Palette[ColorIndex]);
                }
                else Pic(icon, ir, Color.white);
                Beads(c, d * 0.62f, p, Coral);
                string label = b.Kind switch
                {
                    ButtonKind.Undo => PaintStrings.Undo,
                    ButtonKind.Clear => PaintStrings.Clear,
                    ButtonKind.Page => PageIndex < 0 ? PaintStrings.Page : $"{PaintStrings.Page} {PageIndex + 1}/{PageCount}",
                    ButtonKind.Size => $"{PaintStrings.Size} {SizeNames[SizeIndex]}",
                    ButtonKind.Symmetry => PaintStrings.Symmetry,
                    ButtonKind.Mode => CurrentMode == Mode.Paper ? PaintStrings.CameraMode : PaintStrings.PaperMode,
                    ButtonKind.Photo => PaintStrings.Photo,
                    _ => PaintStrings.HandButton(RightHanded),
                };
                int size = Mathf.Clamp(Mathf.RoundToInt(19f * k), 13, 19);
                Words(new Rect(r.x - 14f, r.yMax - 22f * k, r.width + 28f, 26f * k), label, size, camera ? Color.white : Ink, TextAnchor.MiddleCenter,
                      camera ? 2f : 0f);
            }
        }

        /// <summary>The skeleton mirror in the corner (MotionDebugOverlay draws it: the child sees that the TV sees them)
        /// in a wooden frame: a little mirror on the studio's wall.</summary>
        void DrawMirrorFrame()
        {
            if (_mirror == null || !_mirror.Visible) return;
            var body = MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null;
            float aspect = body != null ? body.Aspect : 16f / 9f, h = GameHud.Height, size = _mirror.CornerSize;
            var view = new Rect(_guiWidth - h * size * aspect - 20f, h - h * size - 20f, h * size * aspect, h * size);
            NineFrame("tag", Grow(view, 12f, 12f), Color.white, 22f, 50f);
        }

        void NineFrame(string name, Rect r, Color tint, float corner, float texCorner)
        {
            if (_pass != HudPass.Pictures || !_ui.TryGetValue(name, out var uv)) return;
            _hud.Nine(r, Mathf.Min(corner, Mathf.Min(r.width, r.height) * 0.5f), uv, new Vector2(texCorner * _uvPx.x, texCorner * _uvPx.y), tint, middle: false);
        }

        /// <summary>Two clips holding the paper to the board.</summary>
        void DrawClips()
        {
            foreach (float s in new[] { 0.2f, 0.8f })
            {
                var c = new Vector2(_paper.x + _paper.width * s, _paper.y - 8f);
                Pic("clip", Around(c + new Vector2(4f, 5f), 62f, 78f), new Color(0f, 0f, 0f, 0.25f));
                Pic("clip", Around(c, 62f, 78f), Color.white);
            }
        }

        // ---------------------------------------------------------------------------------------------- on the paper

        /// <summary>Symmetry on: a dotted line down the middle of the sheet (what is painted on one side appears on the other).</summary>
        void DrawSymmetryAxis()
        {
            float x = _paper.center.x;
            var c = new Color(0.48f, 0.38f, 1f, 0.55f);
            for (float y = _paper.yMin + 14f; y < _paper.yMax - 10f; y += 30f) Pic("capsule", new Rect(x - 3f, y, 6f, 16f), c);
        }

        /// <summary>A colouring page: how many of its areas are coloured (stars on a card under the sheet's corner).</summary>
        void DrawProgress()
        {
            var page = Regions;
            if (page == null || page.CountedTotal == 0) return;
            int done = page.CountedDone, total = page.CountedTotal;
            var r = new Rect(_paper.xMin + 10f, _paper.yMax + 10f, 250f, 54f);
            Nine("card", Grow(r, 6f, 6f), Color.white, 22f, 40f);
            Pic("star", new Rect(r.x + 12f, r.y + 7f, 40f, 40f), done == total ? Sun : new Color(0.85f, 0.8f, 0.75f));
            Words(new Rect(r.x + 60f, r.y, 80f, r.height), PaintStrings.Parts(done, total), 24, Ink, TextAnchor.MiddleLeft);
            var bar = new Rect(r.x + 142f, r.y + 21f, 94f, 12f);
            Nine("panel", bar, new Color(0.85f, 0.8f, 0.75f), 6f, 30f);
            if (done > 0) Nine("panel", new Rect(bar.x, bar.y, bar.width * done / total, bar.height), new Color(0.49f, 0.8f, 0.31f), 6f, 30f);
        }

        /// <summary>An area of the page filled up, or a stroke became a shape: a ring pops open there, with stars.</summary>
        void DrawPops()
        {
            float now = Time.unscaledTime;
            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                float t = (now - _pops[i].Start) / 0.7f;
                if (t >= 1f)
                {
                    if (_pass == HudPass.Words) _pops.RemoveAt(i);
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

        /// <summary>A stroke that just settled twinkles: little stars along it, popping in and fading.</summary>
        void DrawGlints()
        {
            float now = Time.unscaledTime;
            for (int i = _glints.Count - 1; i >= 0; i--)
            {
                var g = _glints[i];
                float t = (now - g.Start) / 0.55f;
                if (t >= 1f)
                {
                    if (_pass == HudPass.Words) _glints.RemoveAt(i);
                    continue;
                }
                if (t < 0f) continue;
                float size = g.Size * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * (_scale / ReferenceScale);
                Pic("sparkle", Around(g.At, size), g.Color.WithAlpha(1f - t * t), t * 45f);
            }
        }

        /// <summary>
        /// A hand's pointer. On the paper: a little paintbrush, its tip where it paints, its bristles in the colour (see-through
        /// while the brush is up, a ring the size of the stroke at its tip); over the buttons: a ring whose beads fill.
        /// Two hands: the switch hand shows whether the brush is down.
        /// </summary>
        void DrawCursor(Hand hand)
        {
            var pen = hand.Pen;
            if (!hand.CursorVisible || !pen.Visible) return;
            var g = hand.Cursor;
            float k = _scale / ReferenceScale;
            if (hand.Hover != null || InsidePaper(g) < 0f)
            {
                Pic("ring", Around(g, 52f), hand.Tint);
                Pic("dot", Around(g, 14f), hand.Tint);
                return;
            }
            if (Switched && hand != BrushHand)
            {
                float pulse = SwitchOn ? 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 10f) : 1f;
                if (SwitchOn) Pic("dot", Around(g, 50f * pulse), Palette[ColorIndex].WithAlpha(0.9f));
                Pic("ring", Around(g, 60f * pulse), SwitchOn ? Color.white : hand.Tint.WithAlpha(0.7f));
                return;
            }
            bool down = pen.State == PenState.Painting;
            var colour = Tool == PaintTool.Eraser ? Color.white
                : Tool == PaintTool.Rainbow ? Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime * 0.4f, 1f), 0.75f, 1f)
                : Palette[ColorIndex];
            float brush = Mathf.Max(18f, BrushHudSize * (Tool == PaintTool.Eraser ? 2f : 1f));
            if (!down) Pic("ring", Around(g, brush + 12f), hand.Tint.WithAlpha(0.9f));
            else Pic("glow", Around(g, brush * 2.2f), colour.WithAlpha(0.35f));
            // the brush: its tip (0.07, 0.93 of the picture) on the point
            float s = 96f * k;
            var r = new Rect(g.x - 0.07f * s, g.y - 0.93f * s, s, s);
            float alpha = down ? 1f : 0.8f;
            Pic("cursor", new Rect(r.x + 4f, r.y + 6f, s, s), new Color(0f, 0f, 0f, 0.22f * alpha));
            Pic("cursor", r, Color.white.WithAlpha(alpha));
            Pic("cursor_tint", r, colour.WithAlpha(alpha));
        }

        // ---------------------------------------------------------------------------------------------- cards

        /// <summary>The picture is finished: a "Bravo!" ribbon and confetti over the sheet.</summary>
        void DrawCelebration(float w)
        {
            float t = 4f - (_celebrateUntil - Time.unscaledTime);
            for (int i = 0; i < 80; i++)
            {
                // each piece falls on its own, from above the sheet (a fixed pattern: no state to keep)
                float seed = i * 12.9898f;
                float x = _paper.xMin + Mathf.Repeat(Mathf.Sin(seed) * 43758.5f, 1f) * _paper.width;
                float speed = 260f + 220f * Mathf.Repeat(Mathf.Sin(seed * 1.7f) * 2371.3f, 1f);
                float y = _paper.yMin - 60f - 400f * Mathf.Repeat(Mathf.Sin(seed * 2.3f) * 951.7f, 1f) + speed * t;
                if (y < _paper.yMin - 30f || y > _paper.yMax) continue;
                float sway = Mathf.Sin(t * 5f + i) * 14f;
                float size = 12f + 10f * Mathf.Repeat(i * 0.37f, 1f);
                string piece = i % 3 == 0 ? "star" : i % 3 == 1 ? "capsule" : "dot";
                var colour = Palette[i % 9];
                Pic(piece, Around(new Vector2(x + sway, y), piece == "capsule" ? size * 1.6f : size, size), colour, t * 220f + i * 37f);
            }
            float pop = t < 0.35f ? 1f + 0.25f * Mathf.Sin(Mathf.Clamp01(t / 0.35f) * Mathf.PI) : 1f;
            var c = new Vector2(_paper.center.x, _paper.center.y - 30f);
            Pic("ribbon", Around(c, 760f * pop, 238f * pop), Color.white);
            Words(Around(c + new Vector2(0f, -22f), 600f, 120f), PaintStrings.Bravo, 76, Color.white, TextAnchor.MiddleCenter, 4f, grow: pop);
            var card = Around(c + new Vector2(0f, 150f), 560f, 70f);
            Nine("card", Grow(card, 8f, 8f), Color.white, 24f, 40f);
            Words(card, PaintStrings.PictureDone, 30, Ink);
        }

        /// <summary>
        /// How to paint, shown by a little painter doing it (a child who can't read sees an arm go up and paint come out):
        /// at the start, and when the way changes. It goes when the first stroke starts.
        /// </summary>
        void DrawIntro()
        {
            bool camera = CurrentMode == Mode.Camera;
            var r = new Rect(_frameHud.x - 500f, Mathf.Max(190f, _paper.center.y - 210f), 1000f, 420f);
            Nine("card", Grow(r, 10f, 10f), Color.white, 34f, 40f);
            Pic("tape", Around(new Vector2(r.center.x, r.y + 2f), 220f, 64f), Color.white.WithAlpha(0.95f), -3f);
            DrawFigure(new Vector2(r.x + 180f, r.y + 40f));
            float tx = r.x + 380f, tw = r.width - 410f;
            Words(new Rect(tx, r.y + 30f, tw, 96f), camera ? PaintStrings.CameraTitle : PaintStrings.Title, camera ? 52 : 68, Coral,
                  TextAnchor.MiddleLeft);
            if (Way == PaintWay.StrokesTwoHands)
            {
                Words(new Rect(tx, r.y + 132f, tw, 50f), PaintStrings.PaintWith(RightHanded), 30, Ink, TextAnchor.MiddleLeft);
                Words(new Rect(tx, r.y + 184f, tw, 64f), PaintStrings.SwitchHowTo(RightHanded), 24, Ink, TextAnchor.MiddleLeft);
                Words(new Rect(tx, r.y + 250f, tw, 40f), PaintStrings.StrokesRest, 22, Ink, TextAnchor.MiddleLeft);
            }
            else if (Way == PaintWay.Strokes)
            {
                Words(new Rect(tx, r.y + 132f, tw, 60f), PaintStrings.StrokesHowTo, 36, Ink, TextAnchor.MiddleLeft);
                Words(new Rect(tx, r.y + 196f, tw, 40f), PaintStrings.StrokesRest, 26, Ink, TextAnchor.MiddleLeft);
                Words(new Rect(tx, r.y + 238f, tw, 40f), PaintStrings.StrokesLift, 26, Ink, TextAnchor.MiddleLeft);
            }
            else if (Way == PaintWay.Easy)
            {
                Words(new Rect(tx, r.y + 132f, tw, 60f), PaintStrings.EasyHowTo, 36, Ink, TextAnchor.MiddleLeft);
                Words(new Rect(tx, r.y + 200f, tw, 50f), PaintStrings.EasyStop, 26, Ink, TextAnchor.MiddleLeft);
            }
            else
            {
                Words(new Rect(tx, r.y + 132f, tw, 50f), PaintStrings.PaintWith(RightHanded), 28, Ink, TextAnchor.MiddleLeft);
                Words(new Rect(tx, r.y + 186f, tw, 84f), PaintStrings.SwitchHowTo(RightHanded), 24, Ink, TextAnchor.MiddleLeft);
            }
            string hint = camera ? PaintStrings.CameraHowTo : PageIndex >= 0 ? PaintStrings.PageHowTo : PaintStrings.HowToButtons;
            Words(new Rect(tx, r.y + 300f, tw, 90f), hint, 22, InkMuted, TextAnchor.MiddleLeft);
        }

        /// <summary>
        /// The how-to's painter, in a loop of 4 s: the arm goes up, paint comes out of the brush as it draws a loop (brush
        /// strokes: it stops, the loop turns round and clean, it twinkles), the arm goes down. Two hands: the other hand
        /// goes to the chest first, and when it drops the paint stops although the hand moves on.
        /// </summary>
        void DrawFigure(Vector2 top)
        {
            float t = Mathf.Repeat(Time.unscaledTime, 4f);
            bool two = Switched;
            bool rightPaints = !two || RightHanded;
            float side = rightPaints ? 1f : -1f;   // the screen is a mirror: the right hand is on the screen's right
            float cx = top.x, y0 = top.y;
            Vector2 head = new Vector2(cx, y0 + 62f);
            Vector2 shoulderA = new Vector2(cx + 40f * side, y0 + 138f), shoulderB = new Vector2(cx - 40f * side, y0 + 138f);
            Vector2 restA = new Vector2(cx + 62f * side, y0 + 256f), restB = new Vector2(cx - 62f * side, y0 + 256f);
            Vector2 loopCentre = new Vector2(cx + 122f * side, y0 + 108f);
            float wobble(float k) => Shaped ? 1f + 0.12f * Mathf.Sin(k * 23f) : 1f;
            Vector2 LoopAt(float k, float wob = 1f) =>
                loopCentre + new Vector2(Mathf.Cos(-k * Mathf.PI * 2f) * 44f * side, Mathf.Sin(-k * Mathf.PI * 2f) * 44f) * wob;
            float Ease(float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));

            Vector2 handA = t < 1.5f ? Vector2.Lerp(restA, LoopAt(0f), Ease(0.6f, 1.2f))
                : t < 3f ? LoopAt((t - 1.5f) / 1.5f, wobble((t - 1.5f) / 1.5f))
                : Vector2.Lerp(LoopAt(1f), restA, Ease(3.2f, 3.7f));
            float up = two ? Ease(1f, 1.3f) * (1f - Ease(2.5f, 2.8f)) : 0f;
            Vector2 handB = Vector2.Lerp(restB, new Vector2(cx - 54f * side, y0 + 168f), up);
            float paintFrom = 1.5f, paintTo = two ? 2.5f : 3f;
            var paint = Palette[ColorIndex];
            // the paint: as drawn (a little wobbly), then (brush strokes) settled round with a twinkle
            float fade = t > 3.6f ? 1f - (t - 3.6f) / 0.4f : 1f;
            bool settled = Shaped && t > 3.05f;
            if (t > paintFrom)
                for (float s = paintFrom; s <= Mathf.Min(t, paintTo); s += 0.025f)
                {
                    float k = (s - 1.5f) / 1.5f;
                    var at = LoopAt(k, settled ? 1f : wobble(k));
                    Pic("dot", Around(at, 22f), paint.WithAlpha(fade));
                }
            if (settled && t < 3.6f)
                for (int i = 0; i < 4; i++)
                    Pic("sparkle", Around(LoopAt(i / 4f + 0.12f), 26f * Mathf.Sin(Mathf.InverseLerp(3.05f, 3.6f, t) * Mathf.PI)), Color.white, t * 90f);
            // legs, body, head, arms
            var trousers = new Color(0.36f, 0.4f, 0.62f);
            Limb(new Vector2(cx - 18f, y0 + 238f), new Vector2(cx - 22f, y0 + 330f), trousers, 24f);
            Limb(new Vector2(cx + 18f, y0 + 238f), new Vector2(cx + 22f, y0 + 330f), trousers, 24f);
            Pic("capsule", Around(new Vector2(cx - 24f, y0 + 334f), 40f, 18f), Ink);
            Pic("capsule", Around(new Vector2(cx + 24f, y0 + 334f), 40f, 18f), Ink);
            Pic("kid_body", Around(new Vector2(cx, y0 + 188f), 104f, 130f), Color.white);
            Arm(shoulderB, handB, -side);
            Arm(shoulderA, handA, side);
            Pic("kid_head", Around(head, 120f), Color.white);
            // the brush in the painting hand
            var br = new Rect(handA.x - 0.07f * 64f, handA.y - 0.93f * 64f, 64f, 64f);
            Pic("cursor", br, Color.white);
            Pic("cursor_tint", br, paint);
            if (two && up > 0.6f) Pic("ring", Around(handB, 46f + 6f * Mathf.Sin(t * 12f)), Sun);
        }

        /// <summary>A limb of the how-to's painter: a rounded bar from <paramref name="a"/> to <paramref name="b"/>.</summary>
        void Limb(Vector2 a, Vector2 b, Color colour, float width)
        {
            var d = b - a;
            float len = d.magnitude + width;
            Pic("capsule", Around((a + b) * 0.5f, len, width), colour, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        /// <summary>An arm of the how-to's painter: two bones of 58 px from the shoulder to the hand, the elbow out.</summary>
        void Arm(Vector2 shoulder, Vector2 hand, float outward)
        {
            const float bone = 58f;
            Vector2 d = hand - shoulder;
            float reach = Mathf.Min(d.magnitude, bone * 1.98f);
            Vector2 dir = d.sqrMagnitude > 1e-4f ? d.normalized : Vector2.down;
            Vector2 mid = shoulder + dir * (reach * 0.5f);
            float bend = Mathf.Sqrt(Mathf.Max(0f, bone * bone - reach * reach * 0.25f));
            Vector2 normal = new Vector2(-dir.y, dir.x);
            if (Vector2.Dot(normal, new Vector2(outward, 0.6f)) < 0f) normal = -normal;   // elbows point out and down
            Vector2 elbow = mid + normal * bend;
            Vector2 end = shoulder + dir * reach;
            var sleeve = new Color(0.19f, 0.78f, 0.96f);
            var skin = new Color(1f, 0.82f, 0.69f);
            Limb(shoulder, elbow, sleeve, 22f);
            Limb(elbow, end, skin, 18f);
            Pic("dot", Around(end, 24f), skin);
        }

        /// <summary>A note at the bottom of the screen (a toast, a hint), on a paper slip.</summary>
        void DrawPill(string text, float w)
        {
            if (string.IsNullOrEmpty(text)) return;
            var r = new Rect(w * 0.5f - 460f, 1010f, 920f, 54f);
            Nine("card", Grow(r, 6f, 6f), Color.white, 24f, 40f);
            Words(r, text, text.Length > 70 ? 17 : 24, Ink);
        }

        void DrawStatus(float w)
        {
            var motion = MotionSystem.Instance;
            float now = Time.unscaledTime;
            if (now < _introUntil || now < _celebrateUntil) return;
            bool anyCursor = false;
            foreach (var h in _hands) anyCursor |= h.CursorVisible;
            var brush = BrushHand;
            string status = motion == null || !motion.IsConnected ? $"{PaintStrings.MouseHelp}   ·   {PaintStrings.KeyboardHelp}"
                : motion.ActiveBody == null ? PaintStrings.StepIn
                : !Switched ? (!anyCursor && now - _lastPaintAt > 4f ? PaintStrings.RaiseAHand : null)
                : StrokeCount < 3 && !SwitchOn && brush.CursorVisible && InsidePaper(brush.Cursor) >= 0f ? PaintStrings.RaiseToPaint(RightHanded)
                : null;
            if (status != null) DrawPill(status, w);
        }

        /// <summary>The way to paint, small in the corner on a wooden tag (a grown-up changes it with OK held on the remote).</summary>
        void DrawWay()
        {
            var r = new Rect(18f, GameHud.Height - 80f, 318f, 64f);
            Nine("tag", r, Color.white, 26f, 60f);
            if (_okHeld > 0f)
                Nine("panel", new Rect(r.x + 14f, r.yMax - 11f, (r.width - 28f) * Mathf.Clamp01(_okHeld / WayHoldSeconds), 6f), Coral, 3f, 30f);
            string icon = Way == PaintWay.Strokes ? "icon_way_strokes" : Way == PaintWay.Easy ? "icon_way_free" : "icon_way_two";
            if (Way == PaintWay.StrokesTwoHands)   // brush strokes' icon with the other hand's ring on it
            {
                Pic("badge", Around(new Vector2(r.x + 38f, r.center.y), 50f), Cream);
                Pic("icon_way_strokes", Around(new Vector2(r.x + 38f, r.center.y), 38f), Color.white);
                Pic("ring", Around(new Vector2(r.x + 52f, r.center.y + 14f), 22f), Coral);
            }
            else
            {
                Pic("badge", Around(new Vector2(r.x + 38f, r.center.y), 50f), Cream);
                Pic(icon, Around(new Vector2(r.x + 38f, r.center.y), 38f), Color.white);
            }
            Words(new Rect(r.x + 72f, r.y + 6f, 240f, 30f), PaintStrings.WayName(Way), 22, Ink, TextAnchor.MiddleLeft);
            // (cream: the muted ink was hard to read on the wood)
            Words(new Rect(r.x + 72f, r.y + 32f, 240f, 24f), PaintStrings.WayHint, 16, Cream, TextAnchor.MiddleLeft);
        }
    }
}
