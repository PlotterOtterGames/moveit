using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;

namespace MoveIt.Games.Dress
{
    /// <summary>
    /// Vishu!'s HUD (redrawn plain on 2026-12-23: the clothes are what shines, not the buttons), from tools/dress/hud_art.py:
    ///
    ///   the mirror      the game's name in the corner; the categories in a column on the left (the chosen one on the rose),
    ///                   its items on the right (the worn one with a line round it, its colours under it), the actions at the top
    ///   the show        a roulette of theme cards, a stopwatch while dressing, the stage (curtains, spotlights, the audience
    ///                   with camera flashes), pose cards, the judges' desk and paddles (the judges themselves are 3D:
    ///                   DressJudges), the results as a magazine cover with the runway photo, a gift box with a new magic fabric
    ///
    /// Three batches (<see cref="HudBatch"/>, one draw call each): under the item thumbnails (IMGUI, the outfit's shader),
    /// over them, and over the photos (IMGUI, render textures). The show's pictures are on a second sheet, the batch's
    /// second texture. Words are the batch's too (its glyphs after its pictures).
    /// </summary>
    public sealed partial class DressGame
    {
        HudBatch _hud, _top, _over;
        readonly List<(Rect r, Slot slot, int index)> _thumbDraws = new List<(Rect, Slot, int)>(8);
        readonly List<(Rect r, Texture tex, float degrees, Vector2 pivot)> _photoDraws = new List<(Rect, Texture, float, Vector2)>(2);
        RenderTexture _coverPhoto;
        float _categoryAt = -9f, _poppedAt = -9f, _nextFlash;
        readonly float[] _gemScale = new float[DressCatalog.SlotCount];
        Button _popped;
        /// <summary>Camera flashes in the audience: x, y, when.</summary>
        readonly Vector3[] _flashes = new Vector3[14];
        int _nextFlashSlot;

        const float IntroSeconds = 4.8f, RouletteStart = 0.45f, RouletteSpins = 2.6f;
        float RouletteLands => RouletteStart + RouletteSpins;

        // the interface's few colours: a dark ink, paper, one rose, a warm yellow for stars
        static readonly Color Plum = new Color(0.294f, 0.227f, 0.286f), Cream = new Color(0.984f, 0.961f, 0.933f),
            Gold = new Color(0.929f, 0.733f, 0.341f), Accent = new Color(0.827f, 0.376f, 0.498f), Night = new Color(0.08f, 0.04f, 0.10f),
            Dish = new Color(0.937f, 0.902f, 0.867f), Quiet = new Color(0.294f, 0.227f, 0.286f, 0.72f);

        static readonly string[] SlotIcons = { "cat_top", "cat_bottom", "cat_hair", "cat_head", "cat_face", "cat_back", "cat_hand" };

        void MakeBatches()
        {
            Texture second = _art.Show != null ? _art.Show : Texture2D.whiteTexture;
            _hud = new HudBatch(_art.Ui, second);
            _top = new HudBatch(_art.Ui, second);
            _over = new HudBatch(_art.Ui, second);
            for (int s = 0; s < _gemScale.Length; s++) _gemScale[s] = 1f;
            for (int i = 0; i < _flashes.Length; i++) _flashes[i] = new Vector3(0f, 0f, -9f);
        }

        void DisposeBatches()
        {
            _hud?.Dispose();
            _top?.Dispose();
            _over?.Dispose();
        }

        // ---------------------------------------------------------------- drawing

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || _hud == null || PerfSwitches.Get("hud") == "off") return;
            float w = GameHud.Begin();
            _hud.Clear();
            _top.Clear();
            _over.Clear();
            _thumbDraws.Clear();
            _photoDraws.Clear();
            DrawHud(w);
            _hud.Draw(GUI.matrix);
            foreach (var t in _thumbDraws) DrawThumb(t.r, t.slot, t.index);
            _top.Draw(GUI.matrix);
            foreach (var p in _photoDraws) DrawPhoto(p.r, p.tex, p.degrees, p.pivot);
            _over.Draw(GUI.matrix);
        }

        void DrawHud(float w)
        {
            bool mirror = CurrentMode == Mode.Mirror || CurrentMode == Mode.ShowDressing || CurrentMode == Mode.ShowIntro;
            if (CurrentMode == Mode.ShowWalk || CurrentMode == Mode.ShowJudges || CurrentMode == Mode.ShowResults) DrawStage(w);
            if (mirror) DrawFrame(w);
            switch (CurrentMode)
            {
                case Mode.Mirror:
                case Mode.ShowDressing:
                    DrawWardrobe();
                    if (CurrentMode == Mode.ShowDressing) DrawDressingClock(w);
                    break;
                case Mode.ShowIntro: DrawRoulette(w); break;
                case Mode.ShowWalk: DrawRunway(w); break;
                case Mode.ShowJudges: DrawJudges(w); break;
                case Mode.ShowResults: DrawResults(w); break;
            }
            DrawCursor(_left);
            DrawCursor(_right);
            if (CurrentMode == Mode.Mirror && Time.unscaledTime < _introUntil) DrawIntro(w);
            DrawToast(w);
            DrawCountdown(w);
            DrawPhotoPreview(w);
            if (_flashScreen > 0f) Pic(_over, "white", new Rect(0f, 0f, w, 1080f), new Color(1f, 1f, 1f, Mathf.Clamp01(_flashScreen) * 0.85f));
        }

        // ---------------------------------------------------------------- the mirror

        /// <summary>The game's name in the corner.</summary>
        void DrawFrame(float w)
        {
            if (CurrentMode == Mode.Mirror && Time.unscaledTime < _introUntil) return;      // the title card shows it
            PicAt(_hud, "logo", new Vector2(188f, 84f), 268f, Color.white);
        }

        void DrawWardrobe()
        {
            Button firstCat = null, lastCat = null, firstItem = null, lastItem = null;
            foreach (var b in _buttons)
            {
                if (b.Kind == Kind.Slot)
                {
                    firstCat ??= b;
                    lastCat = b;
                }
                else if (b.Kind == Kind.Item)
                {
                    firstItem ??= b;
                    lastItem = b;
                }
            }
            if (firstCat != null) Strip(firstCat, lastCat);
            if (firstItem != null) Strip(firstItem, lastItem);
            for (int i = 0; i < _buttons.Count; i++)
            {
                var b = _buttons[i];
                bool focused = i == _focus && _remoteFocus;
                if (b.Kind == Kind.Slot) DrawGem(b, focused);
                else if (b.Kind == Kind.Item) DrawCameo(b, focused);
                else DrawCharm(b, focused);
            }
            if (lastItem != null) CategoryRibbon(lastItem);
        }

        /// <summary>The panel behind a column.</summary>
        void Strip(Button first, Button last)
        {
            float r = first.Radius;
            var rect = new Rect(first.Center.x - r - 21f, first.Center.y - r - 20f, 2f * r + 42f, last.Center.y - first.Center.y + 2f * r + 40f);
            NinePic(_hud, "strip", rect, 42f, 40f, Color.white);
        }

        /// <summary>A category: its sign; the chosen one on the rose, a little bigger.</summary>
        void DrawGem(Button b, bool focused)
        {
            int k = b.Index;
            bool chosen = (Slot)k == Category;
            float progress = Mathf.Max(Progress01(_left, b), Progress01(_right, b));
            float r = b.Radius * _gemScale[k] * (1f + 0.07f * progress) * Pop(b);
            PicAt(_hud, "disc", b.Center, r * 2f, chosen ? Accent : Dish);
            PicAt(_hud, SlotIcons[k], b.Center, r * 1.05f, chosen ? Color.white : Quiet);
            Dwell(b.Center, r, progress, focused);
        }

        /// <summary>An item: its picture on a plain dish (the thumbnail drawn by IMGUI in it); the worn one has a rose line round it and its colours
        /// under it. After a category changes they come in one after another.</summary>
        void DrawCameo(Button b, bool focused)
        {
            int index = b.Index;
            bool worn = index >= 0 && Look.Item[(int)Category] == index;
            float progress = Mathf.Max(Progress01(_left, b), Progress01(_right, b));
            float appear = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - _categoryAt - (index + 1) * 0.03f) / 0.18f));
            float r = b.Radius * (1f + 0.07f * progress) * Mathf.Lerp(0.8f, 1f, appear) * Pop(b);
            var c = b.Center;
            PicAt(_hud, "disc", c, r * 2f, Dish);
            if (index < 0) PicAt(_hud, "none", c, r * 0.8f, Quiet);
            else _thumbDraws.Add((Shrink(new Rect(c.x - r, c.y - r, 2f * r, 2f * r), 0.84f), Category, index));
            if (worn)
            {
                PicAt(_top, "ring", c, r * 2.12f, Accent);
                Shades(c, r);
            }
            Dwell(b.Center, r, progress, focused);
        }

        /// <summary>The worn item's colours under it as fabric dots, the chosen one bigger (press again for the next).</summary>
        void Shades(Vector2 c, float r)
        {
            var item = Look.Worn(Category);
            if (item == null) return;
            int n = DressLook.Choices(item, Progress.Finishes);
            float d = 15f, gap = 4f, total = n * d + (n - 1) * gap;
            float x = c.x - total * 0.5f, y = c.y + r + 3f;
            for (int k = 0; k < n; k++)
            {
                Color col;
                if (k < item.Colors.Length)
                {
                    DressCatalog.Rgb(item.Colors[k], out float cr, out float cg, out float cb);
                    col = new Color(cr, cg, cb);
                }
                else col = Color.HSVToRGB((Time.unscaledTime * 0.3f + k * 0.2f) % 1f, 0.5f, 1f);
                bool on = Look.Shade[(int)Category] == k;
                var at = new Vector2(x + k * (d + gap) + d * 0.5f, y);
                PicAt(_top, "swatch", at, (on ? d * 1.7f : d) + 4f, on ? Accent : Cream);
                PicAt(_top, "swatch", at, on ? d * 1.45f : d, col);
            }
        }

        /// <summary>A hand resting on a button: a line closing round it (the remote's focus: all of it).</summary>
        void Dwell(Vector2 c, float r, float progress, bool focused)
        {
            if (progress <= 0f)
            {
                if (focused) PicAt(_top, "ring", c, (r + 7f) * 2.12f, Plum);
                return;
            }
            const int Dots = 44;
            float radius = r + 9f;
            for (int k = 0; k <= progress * Dots; k++)
            {
                float a = -Mathf.PI * 0.5f + k / (float)Dots * Mathf.PI * 2f;
                PicAt(_top, "dwell_dot", c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, 12f, Accent);
            }
        }

        /// <summary>An action: its sign on a round button, its name under it.</summary>
        void DrawCharm(Button b, bool focused)
        {
            float progress = Mathf.Max(Progress01(_left, b), Progress01(_right, b));
            float r = b.Radius * (1f + 0.08f * progress) * Pop(b);
            PicAt(_hud, "shadow", b.Center + new Vector2(0f, 5f), r * 2.24f, new Color(1f, 1f, 1f, 0.32f));
            PicAt(_hud, "disc", b.Center, r * 2f, Cream);
            PicAt(_hud, ActionIcon(b), b.Center, r * 1.0f, Plum);
            string label = b.Kind switch
            {
                Kind.Magic => DressStrings.Magic, Kind.Surprise => DressStrings.Surprise, Kind.Show => DressStrings.Show,
                Kind.Ready => DressStrings.Ready, Kind.Photo => DressStrings.Photo, Kind.Again => DressStrings.AnotherShow,
                Kind.Leave => DressStrings.BackToMirror, Kind.Remove when CanUndo => DressStrings.Undo, _ => DressStrings.RemoveAll,
            };
            float lw = WordsWidth(label, 22) + 34f;
            var tag = new Rect(b.Center.x - lw * 0.5f, b.Center.y + b.Radius * 0.95f + 6f, lw, 36f);
            NinePic(_hud, "tag", tag, 16f, 30f, Color.white);
            Words(_hud, tag, label, 22, Plum);
            Dwell(b.Center, r, progress, focused);
        }

        string ActionIcon(Button b) => b.Kind switch
        {
            Kind.Magic => "act_magic", Kind.Surprise => "act_dice", Kind.Show or Kind.Again => "act_show", Kind.Ready => "act_ready",
            Kind.Photo => "act_photo", Kind.Leave => "act_undo", Kind.Remove when CanUndo => "act_undo", _ => "act_remove",
        };

        /// <summary>The chosen category's name on a label under the items.</summary>
        void CategoryRibbon(Button last)
        {
            string name = DressStrings.SlotName(Category);
            float drop = Back(Mathf.Clamp01((Time.unscaledTime - _categoryAt) / 0.35f));
            float tw = Mathf.Max(170f, WordsWidth(name, 30) + 46f);
            float cx = last.Center.x, cy = last.Center.y + last.Radius + 54f - (1f - drop) * 26f;
            Ribbon(_hud, cx, cy, tw, 1f, Color.white);
            Words(_hud, new Rect(cx - tw * 0.5f, cy - 26f, tw, 50f), name, 30, Color.white, TextAnchor.MiddleCenter);
        }

        /// <summary>A hand's pointer: a white ring round the hand's colour, over everything.</summary>
        void DrawCursor(Hand hand)
        {
            if (!hand.Visible) return;
            PicAt(_over, "cursor", hand.Position, 78f, Color.white);
            PicAt(_over, "swatch", hand.Position, 34f, hand.Tint);
        }

        /// <summary>The title as the game opens: the logo, the tagline, how to choose (a hand on a button, the line closing round it).</summary>
        void DrawIntro(float w)
        {
            float age = Time.unscaledTime - (_introUntil - 8f);
            float pop = Back(Mathf.Clamp01(age / 0.55f));
            float fade = Mathf.Clamp01((_introUntil - Time.unscaledTime) / 0.5f);
            var tint = new Color(1f, 1f, 1f, fade);
            var ink = new Color(Plum.r, Plum.g, Plum.b, fade);
            var card = new Rect(w * 0.5f - 480f, 420f, 960f, 210f);
            NinePic(_top, "tag", card, 44f, 32f, tint);
            PicAt(_top, "logo", new Vector2(w * 0.5f, 350f), 560f * Mathf.LerpUnclamped(0.8f, 1f, pop), tint);
            var hand = new Vector2(card.x + 120f, 534f);
            PicAt(_top, "disc", hand + new Vector2(0f, 6f), 92f, new Color(Dish.r, Dish.g, Dish.b, fade));
            float fill = Mathf.Repeat(Time.unscaledTime / 1.4f, 1f);
            for (int k = 0; k <= fill * 40f; k++)
            {
                float a = -Mathf.PI * 0.5f + k / 40f * Mathf.PI * 2f;
                PicAt(_top, "dwell_dot", hand + new Vector2(0f, 6f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 54f, 11f, new Color(Accent.r, Accent.g, Accent.b, fade));
            }
            PicAt(_top, "hand", hand + new Vector2(18f, 22f), 62f, ink);
            Words(_top, new Rect(card.x + 200f, 502f, card.width - 240f, 40f), DressStrings.HowTo, 26, ink, TextAnchor.MiddleLeft);
            Words(_top, new Rect(card.x + 200f, 552f, card.width - 240f, 40f), DressStrings.HowToColor, 26, ink, TextAnchor.MiddleLeft);
        }

        /// <summary>What was just put on, on a ribbon rising at the bottom; else the status (keys, step in).</summary>
        void DrawToast(float w)
        {
            if (Time.unscaledTime >= _toastUntil || string.IsNullOrEmpty(_toast))
            {
                DrawStatus(w);
                return;
            }
            float age = 2.2f - (_toastUntil - Time.unscaledTime);
            float rise = Back(Mathf.Clamp01(age / 0.3f));
            float fade = Mathf.Clamp01((_toastUntil - Time.unscaledTime) / 0.3f);
            float tw = Mathf.Clamp(WordsWidth(_toast, 32) + 60f, 260f, 1100f);
            float cy = 1024f + (1f - rise) * 60f;
            Ribbon(_top, w * 0.5f, cy, tw, 1f, new Color(1f, 1f, 1f, fade));
            Words(_top, new Rect(w * 0.5f - tw * 0.5f, cy - 26f, tw, 50f), _toast, 32, new Color(1f, 1f, 1f, fade), TextAnchor.MiddleCenter);
        }

        void DrawStatus(float w)
        {
            var motion = MotionSystem.Instance;
            string status = motion == null || !motion.IsConnected ? DressStrings.KeyboardHelp
                : motion.ActiveBody == null ? DressStrings.NoPlayer : null;
            if (status == null || CurrentMode == Mode.ShowWalk || CurrentMode == Mode.ShowJudges || CurrentMode == Mode.ShowIntro) return;
            float tw = WordsWidth(status, 24) + 64f;
            var r = new Rect(w * 0.5f - tw * 0.5f, 1010f, tw, 46f);
            NinePic(_top, "tag", r, 18f, 30f, Color.white);
            Words(_top, r, status, 24, Plum);
        }

        /// <summary>The photo's 3-2-1 on a big round.</summary>
        void DrawCountdown(float w)
        {
            if (_countdown <= 0f) return;
            int n = Mathf.CeilToInt(_countdown);
            float frac = _countdown - Mathf.Floor(_countdown);
            float s = Mathf.LerpUnclamped(1f, 1.3f, frac * frac);
            var c = new Vector2(w * 0.5f, 410f);
            PicAt(_top, "disc", c, 230f * s, Accent);
            Words(_top, new Rect(c.x - 150f, c.y - 90f, 300f, 180f), n.ToString(), 120, Color.white, TextAnchor.MiddleCenter, 0f, null, s);
        }

        /// <summary>The photo just taken, on a polaroid: it pops up, stays a moment, then flies into the album in the corner.</summary>
        void DrawPhotoPreview(float w)
        {
            float age = Time.unscaledTime - _photoShownAt;
            if (_photoPreview == null || age < 0f || age > PhotoShowSeconds + 1.2f) return;
            var album = new Vector2(w - 118f, 948f);
            // on the stage the photo goes straight into the album (a polaroid would cover the model; it's on the cover later)
            if (CurrentMode == Mode.ShowWalk || CurrentMode == Mode.ShowJudges) age = Mathf.Max(age, PhotoShowSeconds + 0.001f);
            if (age > PhotoShowSeconds)
            {
                // the album, a moment longer, its count bouncing as the photo lands
                float bounce = Back(Mathf.Clamp01((age - PhotoShowSeconds) / 0.3f));
                float fade = Mathf.Clamp01((PhotoShowSeconds + 1.2f - age) / 0.3f);
                PicAt(_over, "album", album, 96f * Mathf.LerpUnclamped(1.2f, 1f, bounce), new Color(1f, 1f, 1f, fade));
                Words(_over, new Rect(album.x - 60f, album.y + 40f, 120f, 40f), _photoCount.ToString(), 28, new Color(1f, 1f, 1f, fade),
                      TextAnchor.MiddleCenter, 3f, new Color(Plum.r, Plum.g, Plum.b, fade));
                return;
            }
            float pop = Back(Mathf.Clamp01(age / 0.35f));
            float leave = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((age - (PhotoShowSeconds - 0.6f)) / 0.6f));
            float scale = Mathf.Lerp(0.6f, 1.25f, pop) * Mathf.Lerp(1f, 0.16f, leave);
            var center = Vector2.Lerp(new Vector2(w * 0.5f, 500f), album, leave);
            float pw = 480f * scale, ph = 380f * scale;
            var frame = new Rect(center.x - pw * 0.5f, center.y - ph * 0.5f, pw, ph);
            float degrees = Mathf.Lerp(-3f, -18f, leave) * (1f - 0.3f * leave);
            Pic(_top, "polaroid", frame, Color.white, degrees, center);
            // the photo in its window (34..446 x 34..266 of 480 x 380)
            var window = new Rect(frame.x + 34f * scale, frame.y + 34f * scale, 412f * scale, 232f * scale);
            _photoDraws.Add((window, _photoPreview, degrees, center));
            if (leave < 0.05f)
                Words(_over, new Rect(frame.x, frame.y + 280f * scale, pw, 70f * scale), DressStrings.PhotoSaved(_photoCount), 30, Plum,
                      TextAnchor.MiddleCenter, 0f, null, scale / 1.25f);
            if (age > PhotoShowSeconds - 0.6f) PicAt(_over, "album", album, 96f, Color.white);
        }

        // ---------------------------------------------------------------- the show

        /// <summary>The roulette's position (cards passed): two turns of the seven themes, then on to the theme, slowing
        /// down (eased out).</summary>
        float RouletteAt(float time)
        {
            float total = 2 * DressCatalog.ThemeCount + (int)ShowTheme;
            float k = Mathf.Clamp01((time - RouletteStart) / RouletteSpins);
            return total * (1f - Mathf.Pow(1f - k, 3f));
        }

        /// <summary>The theme's reveal: the mirror dims, "Sfilatë!" drops in, theme cards spin past and slow down onto the
        /// theme, then the minute to dress for it.</summary>
        void DrawRoulette(float w)
        {
            float time = _modeTime;
            Pic(_hud, "white", new Rect(0f, 0f, w, 1080f), new Color(Night.r, Night.g, Night.b, 0.6f * Mathf.Clamp01(time / 0.3f)));
            float drop = Back(Mathf.Clamp01(time / 0.45f));
            float ty = 150f - (1f - drop) * 110f;
            Ribbon(_hud, w * 0.5f, ty, 520f, 1.3f, Color.white);
            Words(_hud, new Rect(w * 0.5f - 320f, ty - 38f, 640f, 76f), DressStrings.ShowTitle, 56, Color.white, TextAnchor.MiddleCenter);
            float p = RouletteAt(time);
            bool landed = time >= RouletteLands;
            float landAge = time - RouletteLands;
            int chosen = Mathf.RoundToInt(RouletteAt(RouletteLands));
            var middle = new Vector2(w * 0.5f, 520f);
            int first = Mathf.FloorToInt(p) - 3, last = Mathf.FloorToInt(p) + 3;
            for (int i = first; i <= last; i++)
            {
                float d = i - p;
                float near = Mathf.Clamp01(1f - Mathf.Abs(d));
                float s = 0.8f + 0.38f * near;
                if (landed && i == chosen) s *= 1f + 0.22f * Back(Mathf.Clamp01(landAge / 0.35f));
                float alpha = Mathf.Clamp01(1.6f - Mathf.Abs(d) * 0.42f);
                if (landed && i != chosen) alpha *= Mathf.Clamp01(1f - landAge / 0.35f);
                if (alpha <= 0.01f) continue;
                var theme = (Theme)(((i % DressCatalog.ThemeCount) + DressCatalog.ThemeCount) % DressCatalog.ThemeCount);
                var c = new Vector2(w * 0.5f + d * 270f, middle.y);
                float cw = 220f * s, ch = 296f * s;
                Pic(_hud, "card_" + ThemeKey(theme), new Rect(c.x - cw * 0.5f, c.y - ch * 0.5f, cw, ch), new Color(1f, 1f, 1f, alpha));
                Words(_hud, new Rect(c.x - 110f, c.y + 108f * s - 18f, 220f, 36f), DressStrings.ThemeName(theme), 24,
                      new Color(Plum.r, Plum.g, Plum.b, alpha), TextAnchor.MiddleCenter, 0f, null, s);
            }
            if (!landed) return;
            float rise = Back(Mathf.Clamp01((landAge - 0.25f) / 0.35f));
            if (rise <= 0f) return;
            float hint = Mathf.Clamp01((landAge - 0.6f) / 0.3f);
            if (hint > 0f)
            {
                PicAt(_hud, "stopwatch", new Vector2(w * 0.5f - 300f, 828f + (1f - rise) * 40f), 96f, new Color(1f, 1f, 1f, hint));
                Words(_hud, new Rect(w * 0.5f - 240f, 804f + (1f - rise) * 40f, 640f, 50f), DressStrings.DressFor(Mathf.RoundToInt(dressSeconds)), 28,
                      new Color(1f, 1f, 1f, hint), TextAnchor.MiddleLeft, 3f, new Color(Plum.r, Plum.g, Plum.b, hint));
            }
        }

        /// <summary>The dressing time: the theme's card, its name on a ribbon, a stopwatch counting down (it shakes and
        /// blushes in the last ten seconds), and how to finish early.</summary>
        void DrawDressingClock(float w)
        {
            float left = Mathf.Max(0f, dressSeconds - _modeTime);
            float t = Time.unscaledTime;
            bool hurry = left <= 10f;
            float tick = left - Mathf.Floor(left);
            float shake = hurry ? Mathf.Sin(t * 42f) * 4f * tick : 0f;
            var cardRect = new Rect(w * 0.5f - 372f, 892f, 220f * 0.4f, 296f * 0.4f);
            Pic(_hud, "card_" + ThemeKey(ShowTheme), cardRect, Color.white, -7f);
            string name = DressStrings.ThemeIs(DressStrings.ThemeName(ShowTheme));
            float tw = Mathf.Max(260f, WordsWidth(name, 32) + 50f);
            float rx = w * 0.5f - 40f;
            Ribbon(_hud, rx, 930f, tw, 1f, Color.white);
            Words(_hud, new Rect(rx - tw * 0.5f, 904f, tw, 50f), name, 32, Color.white, TextAnchor.MiddleCenter);
            Words(_hud, new Rect(rx - 300f, 968f, 600f, 36f), DressStrings.ReadyHint, 22, Color.white, TextAnchor.MiddleCenter, 3f, Plum);
            var c = new Vector2(w * 0.5f + 250f + shake, 940f);
            float size = 150f * (hurry ? 1f + 0.08f * tick : 1f);
            var tint = hurry ? Color.Lerp(Color.white, new Color(1f, 0.62f, 0.62f), 0.5f + 0.5f * Mathf.Sin(t * 10f)) : Color.white;
            PicAt(_hud, "stopwatch", c, size, tint);
            // the face's middle sits 0.1 of the cell's half width below its centre (hud_art.stopwatch); the hand turns once
            float k = size / 208f;
            var face = c + new Vector2(0f, 10.4f * k);
            float hand = (1f - left / Mathf.Max(1f, dressSeconds)) * 360f;
            Pic(_hud, "white", new Rect(face.x - 2.5f * k, face.y - 44f * k, 5f * k, 44f * k), Plum, hand, face);
            Words(_hud, new Rect(face.x - 50f, face.y - 6f, 100f, 50f), Mathf.CeilToInt(left).ToString(), 34, hurry ? new Color(0.85f, 0.1f, 0.25f) : Plum);
        }

        /// <summary>In front of the runway: velvet curtains while they open, the audience along the bottom (heads bobbing, phones up) with
        /// camera flashes. The stage itself, the open curtains and the spotlights are behind the player (DressGame.UpdatePicture).</summary>
        void DrawStage(float w)
        {
            float t = Time.unscaledTime;
            bool walk = CurrentMode == Mode.ShowWalk;
            float open = walk ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_modeTime - 0.15f) / 1.05f)) : 1f;
            string hide = PerfSwitches.Get("stagehide");   // PerfLab: audience,curtains,spots left out (their price)
            // (behind the judges' desk and the curtains nobody sees the audience: it goes once the desk is up)
            if ((walk || (CurrentMode == Mode.ShowJudges && _modeTime < 0.6f)) && !hide.Contains("audience"))
            {
                float bob = Mathf.Abs(Mathf.Sin(t * 4.2f)) * 5f;
                for (float x = -40f; x < w; x += 1000f) Pic(_hud, "audience", new Rect(x, 890f - bob, 1000f, 255f), Color.white);
            }
            Flashes();
            float cw = Mathf.Lerp(w * 0.5f + 60f, 280f, open);
            if (!_stageOpen && !hide.Contains("curtains"))      // (drawn aside they are part of the stage's picture)
            {
                Pic(_hud, "curtain", new Rect(-10f, -30f, cw, 1150f), Color.white);
                Pic(_hud, "curtain", new Rect(w + 10f, -30f, -cw, 1150f), Color.white);
            }
        }

        void Flashes()
        {
            float t = Time.unscaledTime;
            foreach (var f in _flashes)
            {
                float age = t - f.z;
                if (age < 0f || age > 0.3f) continue;
                float k = 1f - age / 0.3f;
                PicAt(_hud, "flash", new Vector2(f.x, f.y), 96f * (0.5f + 0.7f * k), new Color(1f, 1f, 1f, k));
            }
        }

        /// <summary>A camera flash somewhere in the audience (or several at once: a pose that counted).</summary>
        void Flash(int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                _flashes[_nextFlashSlot] = new Vector3(Random.Range(80f, _guiWidth - 80f), Random.Range(905f, 1050f), Time.unscaledTime + i * 0.05f);
                _nextFlashSlot = (_nextFlashSlot + 1) % _flashes.Length;
            }
        }

        /// <summary>The runway: the pose to strike on a card on the right (Just Dance's cards: one clear figure), the next
        /// ones stacked behind it, its name on a ribbon, the hold filling a row of lights; "Bukur!" on a sticker burst when
        /// it counts (the audience's flashes go off).</summary>
        void DrawRunway(float w)
        {
            if (_modeTime < 1.2f || Poses == null || PoseIndex >= Poses.Length) return;
            var pose = Poses[PoseIndex];
            float t = Time.unscaledTime;
            var cardC = new Vector2(w - 262f, 440f);
            for (int k = Poses.Length - 1; k > PoseIndex; k--)
            {
                float off = (k - PoseIndex) * 20f;
                Pic(_hud, "pose_card", Rc(cardC + new Vector2(off, -off), 240f, 305f), new Color(0.72f, 0.66f, 0.82f), 5f * (k - PoseIndex));
            }
            float slide = Back(Mathf.Clamp01((_modeTime - 1.2f) / 0.35f));
            var c = cardC + new Vector2((1f - slide) * 420f, 0f);
            float bob = _poseDone ? 1.08f : 1f + 0.025f * Mathf.Sin(t * 5f);
            Pic(_hud, "pose_card", Rc(c, 260f * bob, 330f * bob), Color.white);
            PicAt(_hud, "pose2_" + PoseKey(pose), c + new Vector2(0f, -8f), 226f * bob, Color.white);
            for (int k = 0; k < Poses.Length; k++)
            {
                bool done = k < PoseIndex || (k == PoseIndex && _poseDone);
                PicAt(_hud, done ? "star_full" : "star_empty", new Vector2(c.x - 40f + k * 40f, c.y - 186f * bob), 36f, Color.white);
            }
            string poseName = DressStrings.PoseName(pose);
            float tw = Mathf.Max(230f, WordsWidth(poseName, 30) + 46f);
            Ribbon(_hud, c.x, c.y + 205f, tw, 1f, Color.white);
            Words(_hud, new Rect(c.x - tw * 0.5f, c.y + 179f, tw, 50f), poseName, 30, Color.white, TextAnchor.MiddleCenter);
            float meter = _poseDone ? 1f : PoseMeter;
            for (int i = 0; i < 10; i++)
            {
                bool lit = i < Mathf.RoundToInt(meter * 10f);
                PicAt(_hud, "dwell_dot", new Vector2(c.x - 108f + i * 24f, c.y + 262f), lit ? 18f : 12f, lit ? Color.white : new Color(1f, 1f, 1f, 0.4f));
            }
            var bc = new Vector2(w * 0.5f, 214f);
            if (_poseDone)
            {
                bool good = PoseScores[PoseIndex] >= 0.75f;
                string text = good ? (PoseIndex % 2 == 0 ? DressStrings.Beautiful : DressStrings.Wonderful) : DressStrings.NeverMind;
                float pop = Back(Mathf.Clamp01((_modeTime - _poseDoneAt) / 0.3f));
                if (good) PicAt(_top, "burst", bc, 520f * pop, Color.white);
                Words(_top, Rc(bc, 560f, 120f), text, 60, Color.white, TextAnchor.MiddleCenter, good ? 0f : 4f, Plum, pop);
            }
            else if (_modeTime < 2.8f && PoseIndex == 0)
            {
                float pop = Back(Mathf.Clamp01((_modeTime - 1.2f) / 0.3f));
                Ribbon(_top, bc.x, bc.y, 440f * pop, 1.3f * pop, Color.white);
                Words(_top, Rc(bc + new Vector2(0f, -6f), 520f, 90f), DressStrings.OnStage, 56, Color.white, TextAnchor.MiddleCenter, 0f, null, pop);
            }
        }

        /// <summary>The judges: their desk across the bottom with their names, the 3D judges behind it (DressJudges), each
        /// raising a paddle with their stars in turn, then their remark in a speech bubble.</summary>
        void DrawJudges(float w)
        {
            float t = Time.unscaledTime;
            float rise = Back(Mathf.Clamp01(_modeTime / 0.5f));
            float dw = 1472f, dh = 230f, top = 1080f - dh + 10f + (1f - rise) * 260f;
            bool threeD = _judges != null && _judges.HasJudges;
            Pic(_hud, "desk", new Rect(w * 0.5f - dw * 0.5f, top, dw, dh), Color.white);
            for (int j = 0; j < 3; j++)
            {
                float px = w * 0.5f + (j - 1) * DressJudges.Spacing;
                Words(_hud, Rc(new Vector2(px, top + 108f), 230f, 48f), DressStrings.JudgeName((Judge)j), 30, Cream);
                if (Verdicts == null || j >= Verdicts.Length) continue;
                var v = Verdicts[j];
                float score = JudgeStart + j * JudgeGap + JudgeThink;
                float since = _modeTime - score;
                if (since < 0f) continue;
                // the paddle: its stick's end in the hand, swaying a little
                float raised = Mathf.SmoothStep(0f, 1f, since / 0.3f);
                var hand = threeD ? _judges.PaddleAt(j, out raised) : new Vector2(px + 110f, top - 40f - 120f * raised);
                float size = 150f;
                float tilt = Mathf.Sin(since * 3f + j) * 4f + (j == 2 ? -20f : (j - 1) * 7f);     // (Dino's arms are short: away from his face)
                var center = hand + new Vector2(0f, -size * 0.75f);   // the stick's end is 0.75 of the width below the middle
                var rect = new Rect(center.x - size * 0.5f, center.y - size * 280f / 176f * 0.5f, size, size * 280f / 176f);
                Pic(_hud, "paddle", rect, Color.white, tilt, hand);
                var disc = Turn(center + new Vector2(0f, -size * 0.1f), hand, tilt);
                int shown = Mathf.Clamp(Mathf.FloorToInt((since - 0.25f) / StarGap) + 1, 0, v.Stars);
                Words(_hud, Rc(disc + new Vector2(0f, -12f), 120f, 80f), shown.ToString(), 64, Plum);
                for (int s = 0; s < v.Stars; s++)
                {
                    float at = 0.25f + (s + 1) * StarGap;
                    if (since < at) break;
                    float pop = Back(Mathf.Clamp01((since - at) / 0.2f));
                    float a = (s - (v.Stars - 1) * 0.5f) * 0.42f;
                    var sp = disc + new Vector2(Mathf.Sin(a) * 52f, 30f + (1f - Mathf.Cos(a)) * 30f);
                    PicAt(_hud, "star_full", sp, 26f * pop, Color.white);
                }
                // the remark, once the stars are up
                float bubble = Mathf.Clamp01((since - 0.4f - v.Stars * StarGap) / 0.25f);
                if (bubble <= 0f) continue;
                string remark = DressStrings.RemarkText(v.Remark, ShowTheme);
                var head = threeD ? _judges.HeadTop(j) : new Vector2(px, top - 210f);
                float bw = Mathf.Clamp(WordsWidth(remark, 24) + 44f, 160f, 400f);
                bool twoLines = WordsWidth(remark, 24) + 44f > 400f;
                float bh = twoLines ? 92f : 62f;
                float pop2 = Back(bubble);
                var bc = new Vector2(Mathf.Clamp(px, bw * 0.5f + 20f, w - bw * 0.5f - 20f), Mathf.Min(head.y - bh * 0.5f - 24f, top - 260f));
                var br = Rc(bc, bw * pop2, bh * pop2);
                NinePic(_top, "speech", br, 26f, 34f, Color.white);
                PicAt(_top, "speech_tail", new Vector2(px, br.yMax + 8f * pop2), 30f * pop2, Color.white);
                if (pop2 > 0.9f)
                {
                    if (!twoLines) Words(_top, br, remark, 24, Plum);
                    else
                    {
                        int cut = SplitAt(remark);
                        Words(_top, new Rect(br.x, br.y + 6f, br.width, 40f), remark.Substring(0, cut), 24, Plum);
                        Words(_top, new Rect(br.x, br.y + 44f, br.width, 40f), remark.Substring(cut).Trim(), 24, Plum);
                    }
                }
            }
        }

        /// <summary>The results: a magazine cover with the runway's photo (the masthead, the theme as its issue, the
        /// judges' words as its lines, the stars on a sticker, a barcode), the stars won beside it, a gift box opening on a
        /// new magic fabric, and the next show or back to the mirror (the buttons at the top).</summary>
        void DrawResults(float w)
        {
            float age = _modeTime;
            float t = Time.unscaledTime;
            Pic(_hud, "white", new Rect(0f, 0f, w, 1080f), new Color(Night.r, Night.g, Night.b, 0.55f * Mathf.Clamp01(age / 0.4f)));
            float pop = Back(Mathf.Clamp01((age - 0.15f) / 0.5f));
            if (pop > 0f)
            {
                float cw = 450f * Mathf.LerpUnclamped(0.4f, 1f, pop), ch = cw * 4f / 3f;
                var cc = new Vector2(w * 0.5f - 230f, 570f);
                NinePic(_top, "paper", Rc(cc, cw + 30f, ch + 30f), 20f, 24f, Color.white);
                var photo = Rc(cc, cw, ch);
                if (_coverPhoto != null) _photoDraws.Add((photo, _coverPhoto, 0f, cc));
                else Pic(_top, "white", photo, new Color(0.35f, 0.2f, 0.45f));
                float k = cw / 450f;
                PicAt(_over, "logo_white", new Vector2(cc.x, photo.y + 78f * k), cw * 0.88f, Color.white);
                Words(_over, new Rect(photo.x, photo.yMax - 84f * k, cw, 56f * k), DressStrings.ThemeName(ShowTheme), 40, Color.white,
                      TextAnchor.MiddleCenter, 3f, Plum, k);
            }
            // beside the cover: the stars won, then the next magic fabric (or the one just won, out of its gift box)
            var side = new Vector2(w * 0.5f + 330f, 300f);
            float total = Back(Mathf.Clamp01((age - 0.5f) / 0.4f));
            Words(_hud, Rc(side, 560f, 80f), DressStrings.Total(ShowStars), 52, Gold, TextAnchor.MiddleCenter, 4f, Plum, total);
            for (int s = 0; s < 3; s++)
            {
                float at = 0.8f + s * 0.18f;
                float sp = Back(Mathf.Clamp01((age - at) / 0.25f));
                if (sp > 0f) PicAt(_hud, "star_full", side + new Vector2((s - 1) * 96f, 92f), 86f * sp, Color.white, (s - 1) * 10f);
            }
            if (_unlocked.Count > 0) DrawGift(side + new Vector2(0f, 330f), age);
            else
            {
                float k2 = Mathf.Clamp01((age - 1.4f) / 0.4f);
                if (Progress.StarsToNext >= 0 && k2 > 0f)
                {
                    var next = (Finish)(Progress.Finishes + 1);
                    PicAt(_hud, FabricArt(next), side + new Vector2(0f, 300f), 150f, new Color(0.6f, 0.55f, 0.7f, k2));
                    Words(_hud, Rc(side + new Vector2(0f, 420f), 640f, 50f), DressStrings.StarsTo(Progress.StarsToNext, DressStrings.FinishName(next)), 28,
                          new Color(1f, 1f, 1f, k2), TextAnchor.MiddleCenter, 3f, new Color(Plum.r, Plum.g, Plum.b, k2));
                }
                else if (k2 > 0f)
                    Words(_hud, Rc(side + new Vector2(0f, 300f), 640f, 50f), DressStrings.AllFinishes, 28, new Color(1f, 1f, 1f, k2),
                          TextAnchor.MiddleCenter, 3f, new Color(Plum.r, Plum.g, Plum.b, k2));
            }
            for (int i = 0; i < _buttons.Count; i++) DrawCharm(_buttons[i], i == _focus && _remoteFocus);
        }

        /// <summary>A new magic fabric: the gift box bounces in, its lid flies off, the fabric rises out of it sparkling.</summary>
        void DrawGift(Vector2 c, float age)
        {
            var finish = _unlocked[_unlocked.Count - 1];
            float appear = Back(Mathf.Clamp01((age - 1.2f) / 0.35f));
            if (appear <= 0f) return;
            float open = Mathf.Clamp01((age - 2.0f) / 0.4f);
            float shake = open <= 0f && age > 1.55f ? Mathf.Sin(age * 40f) * 4f : 0f;
            if (open > 0f)
            {
                float rise = Back(open);
                PicAt(_hud, FabricArt(finish), c + new Vector2(0f, -110f * rise), 160f * rise, Color.white, Mathf.Sin(age * 2f) * 6f);
            }
            PicAt(_hud, "gift_box", c + new Vector2(shake, 0f), 220f * appear, Color.white);
            var lid = c + new Vector2(shake, -50f * appear) + new Vector2(open * 170f, -open * 220f + open * open * 120f);
            PicAt(_hud, "gift_lid", lid, 220f * appear, Color.white, open * 120f);
            if (open > 0.6f)
            {
                Words(_hud, Rc(c + new Vector2(0f, 150f), 640f, 60f), DressStrings.Unlocked(DressStrings.FinishName(finish)), 40, Gold, TextAnchor.MiddleCenter, 4f, Plum);
                Words(_hud, Rc(c + new Vector2(0f, 204f), 640f, 40f), DressStrings.UnlockedHint, 22, Color.white, TextAnchor.MiddleCenter, 3f, Plum);
            }
        }

        static string FabricArt(Finish f) => f switch
        {
            Finish.Rainbow => "fabric_rainbow", Finish.Glitter => "fabric_glitter", Finish.Gold => "fabric_gold", _ => "fabric_galaxy",
        };

        // ---------------------------------------------------------------- animation

        /// <summary>The HUD's own motion (from Animate): the chosen category grows, the stage's flashes.</summary>
        void AnimateHud(float dt)
        {
            float t = Time.unscaledTime;
            for (int s = 0; s < _gemScale.Length; s++)
                _gemScale[s] = Mathf.Lerp(_gemScale[s], (Slot)s == Category ? 1.12f : 1f, 1f - Mathf.Exp(-dt / 0.07f));
            if ((CurrentMode == Mode.ShowWalk && _modeTime > 1f) || CurrentMode == Mode.ShowJudges)
            {
                if (t >= _nextFlash)
                {
                    Flash();
                    _nextFlash = t + Random.Range(0.12f, 0.6f);
                }
            }
        }

        /// <summary>A button was pressed: it pops.</summary>
        void OnPressed(Button b)
        {
            _popped = b;
            _poppedAt = Time.unscaledTime;
        }

        /// <summary>A whole new look (Surprise): a magical-girl transformation, light rising up the body with sparkles
        /// spiralling round it, the pieces popping in as it passes (DressFx).</summary>
        void Transformation()
        {
            _fx?.Transformation(_pose);
        }

        /// <summary>How big a button is as it is pressed (a quick pop).</summary>
        float Pop(Button b)
        {
            if (b != _popped) return 1f;
            float k = Mathf.Clamp01((Time.unscaledTime - _poppedAt) / 0.3f);
            return k >= 1f ? 1f : Mathf.LerpUnclamped(1.25f, 1f, Back(k));
        }

        /// <summary>The HUD's point (y down) in the scene (HUD pixels, y up): where particles go.</summary>
        static Vector2 ToWorldGui(Vector2 gui) => new Vector2(gui.x, 1080f - gui.y);

        // ---------------------------------------------------------------- pictures and words

        /// <summary>A picture by name, from the interface sheet or the show's (the batch's second texture).</summary>
        bool FindArt(string name, out Rect uv, out bool show)
        {
            if (_art.HasUi(name))
            {
                uv = _art.UiRect(name);
                show = false;
                return true;
            }
            if (_art.HasShow(name))
            {
                uv = _art.ShowRect(name);
                show = true;
                return true;
            }
            uv = default;
            show = false;
            return false;
        }

        /// <summary>A picture's size in its sheet (px).</summary>
        Vector2 Size(string name)
        {
            if (!FindArt(name, out var uv, out bool show)) return Vector2.one;
            Texture tex = show ? _art.Show : _art.Ui;
            return tex == null ? Vector2.one : new Vector2(uv.width * tex.width, uv.height * tex.height);
        }

        void Pic(HudBatch b, string name, Rect r, Color tint, float degrees = 0f) => Pic(b, name, r, tint, degrees, r.center);

        void Pic(HudBatch b, string name, Rect r, Color tint, float degrees, Vector2 pivot)
        {
            if (!FindArt(name, out var uv, out bool show)) return;
            if (name == "white") uv = new Rect(uv.center - uv.size * 0.125f, uv.size * 0.25f);   // a fill: its middle only (Stretched)
            b.Picture(r, uv, tint, show, degrees, pivot);
        }

        /// <summary>A piece that is the same all along x (<paramref name="alongX"/>) or y, stretched that way: only its middle
        /// quarter is sampled, so its cut ends and the sheet's empty gap beside them (half a texel of it under bilinear
        /// filtering) aren't smeared into a faded stripe where it meets the next piece (the frame's edges are a 64 px tile
        /// stretched ~25 times across the screen: a 25 px stripe at each corner on the TV).</summary>
        void Stretched(HudBatch b, string name, Rect r, Color tint, bool alongX)
        {
            if (!FindArt(name, out var uv, out bool show)) return;
            if (alongX)
            {
                uv.x += uv.width * 0.375f;
                uv.width *= 0.25f;
            }
            else
            {
                uv.y += uv.height * 0.375f;
                uv.height *= 0.25f;
            }
            b.Picture(r, uv, tint, show, 0f, r.center);
        }

        /// <summary>A picture centred at <paramref name="c"/>, <paramref name="width"/> wide (its height by its shape).</summary>
        void PicAt(HudBatch b, string name, Vector2 c, float width, Color tint, float degrees = 0f)
        {
            var size = Size(name);
            float h = width * size.y / Mathf.Max(1f, size.x);
            Pic(b, name, new Rect(c.x - width * 0.5f, c.y - h * 0.5f, width, h), tint, degrees);
        }

        /// <summary>A picture in nine pieces over <paramref name="r"/>: corners <paramref name="corner"/> HUD px on the
        /// screen, <paramref name="sheetCorner"/> px of the sheet.</summary>
        void NinePic(HudBatch b, string name, Rect r, float corner, float sheetCorner, Color tint)
        {
            if (!FindArt(name, out var uv, out bool show)) return;
            Texture tex = show ? _art.Show : _art.Ui;
            if (tex == null) return;
            corner = Mathf.Min(corner, r.width * 0.5f, r.height * 0.5f);
            if (r.height - 2f * corner < 10f) corner = r.height * 0.5f;     // a strip that thin would come from a blurred mip level
            b.Nine(r, corner, uv, new Vector2(sheetCorner / tex.width, sheetCorner / tex.height), tint, true, !show);
        }

        /// <summary>A label with a band <paramref name="band"/> wide centred at (<paramref name="cx"/>,
        /// <paramref name="cy"/>): its two ends (96 x 112 px, the band 38 px in from their outer edge, its middle 47.6 px
        /// from their top) and the band stretched between them.</summary>
        void Ribbon(HudBatch b, float cx, float cy, float band, float k, Color tint)
        {
            float mw = Mathf.Max(0f, band - 116f * k);
            float x0 = cx - 38f * k - (mw + 116f * k) * 0.5f, top = cy - 47.6f * k;
            Pic(b, "ribbon_l", new Rect(x0, top, 96f * k, 112f * k), tint);
            if (mw > 0f) Stretched(b, "ribbon_mid", new Rect(x0 + 96f * k - 1.5f, top, mw + 3f, 112f * k), tint, true);     // over the ends' soft edges
            Pic(b, "ribbon_r", new Rect(x0 + 96f * k + mw, top, 96f * k, 112f * k), tint);
        }

        static void Words(HudBatch b, Rect r, string text, int size, Color c, TextAnchor anchor = TextAnchor.MiddleCenter, float outline = 0f,
                          Color? outlineColour = null, float grow = 1f)
        {
            if (string.IsNullOrEmpty(text) || c.a <= 0.01f || grow <= 0.05f) return;
            SportHud.Text(b, r, text, size, c, anchor, outline, outlineColour, true, grow);
        }

        /// <summary>A line's width in HUD px (bold), measured once per text and size.</summary>
        static float WordsWidth(string text, int size)
        {
            var key = (text, size);
            if (!_widths.TryGetValue(key, out float width))
            {
                if (_widths.Count > 256) _widths.Clear();
                _widths[key] = width = SportHud.Width(text, size) * 1.06f;
            }
            return width;
        }

        static readonly Dictionary<(string, int), float> _widths = new Dictionary<(string, int), float>();

        /// <summary>Where to break a line in two: the space nearest its middle.</summary>
        static int SplitAt(string text)
        {
            int mid = text.Length / 2, best = mid;
            for (int d = 0; d < mid; d++)
            {
                if (mid + d < text.Length && text[mid + d] == ' ') return mid + d;
                if (mid - d > 0 && text[mid - d] == ' ') return mid - d;
            }
            return best;
        }

        /// <summary>An item's picture, coloured like it would be worn (<see cref="WardrobeThumbs"/>).</summary>
        void DrawThumb(Rect r, Slot slot, int index)
        {
            GUI.DrawTextureWithTexCoords(r, _thumbs.Sheet, WardrobeThumbs.Uv(slot, index), true);
        }

        /// <summary>A photo (a render texture) drawn by IMGUI, turned like the polaroid it sits in.</summary>
        static void DrawPhoto(Rect r, Texture tex, float degrees, Vector2 pivot)
        {
            if (tex == null) return;
            var old = GUI.matrix;
            if (degrees != 0f)
                GUI.matrix = old * Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, degrees), Vector3.one) * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
            GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, false);
            GUI.matrix = old;
        }

        static Vector2 Turn(Vector2 p, Vector2 pivot, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            Vector2 d = p - pivot;
            return pivot + new Vector2(d.x * c - d.y * s, d.x * s + d.y * c);
        }

        static Rect Rc(Vector2 c, float w, float h) => new Rect(c.x - w * 0.5f, c.y - h * 0.5f, w, h);

        static Rect Shrink(Rect r, float k) => new Rect(r.center.x - r.width * k * 0.5f, r.center.y - r.height * k * 0.5f, r.width * k, r.height * k);

        /// <summary>An overshooting ease (0..1, a little past 1 on the way).</summary>
        static float Back(float t)
        {
            t = Mathf.Clamp01(t) - 1f;
            return t * t * (2.7f * t + 1.7f) + 1f;
        }

        static string ThemeKey(Theme t) => t.ToString().ToLowerInvariant();

        static string PoseKey(ShowPose p) => p switch
        {
            ShowPose.Star => "star", ShowPose.Hips => "hips", ShowPose.Heart => "heart", ShowPose.Wave => "wave",
            ShowPose.Super => "super", _ => "plane",
        };
    }
}
