using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;

namespace MoveIt.Games.Dress
{
    /// <summary>
    /// Vishu!'s HUD: the magic boutique (the console polish, 2026-11-23). After the acclaimed dress-up games (Style Savvy's
    /// airy boutique, Infinity Nikki's gilded wardrobe, Dress to Impress's theme, timer and runway, a TV talent show's
    /// judges with their paddles, the purikura photo as a keepsake), drawn from tools/dress/hud_art.py in Tundu's house
    /// style:
    ///
    ///   the mirror      a white-lacquered vanity frame with gold beading, warm bulbs that twinkle (a light runs down them
    ///                   when something is put on), the logo in its corner
    ///   the wardrobe    the categories as jewels in gold bezels (the chosen one grows, a halo turns round it), the items in
    ///                   cameo frames (the worn one glows, a gold star sticker, its colours as fabric dots; the column flips
    ///                   in after a category changes), the category's name on a satin ribbon under them
    ///   the actions     charms hanging from the frame on chains (a wand, a gift, a star rosette, a camera, an empty
    ///                   hanger), swinging when a hand arrives and when pressed, each with a paper tag
    ///   the show        a roulette of theme cards, a stopwatch while dressing, the stage (velvet curtains, a valance,
    ///                   spotlights, the audience with camera flashes), pose cards like Just Dance's, a sticker burst for
    ///                   "Bukur!", the judges' desk and paddles (the judges themselves are 3D: DressJudges), the results as
    ///                   a magazine cover with the runway photo, a gift box with a new magic fabric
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
        float _categoryAt = -9f, _chaseAt = -9f, _transformAt = -9f, _poppedAt = -9f, _nextFlash;
        readonly float[] _wornAt = new float[DressCatalog.SlotCount];
        readonly float[] _gemScale = new float[DressCatalog.SlotCount];
        /// <summary>The charms' swing (degrees) and its speed, by <see cref="Kind"/>.</summary>
        readonly float[] _swing = new float[16], _swingSpeed = new float[16];
        Button _popped, _hoverLeft, _hoverRight;
        /// <summary>Camera flashes in the audience: x, y, when.</summary>
        readonly Vector3[] _flashes = new Vector3[14];
        int _nextFlashSlot;

        const float IntroSeconds = 4.8f, RouletteStart = 0.45f, RouletteSpins = 2.6f;
        float RouletteLands => RouletteStart + RouletteSpins;

        static readonly Color Plum = new Color(0.23f, 0.15f, 0.28f), Cream = new Color(1f, 0.965f, 0.92f),
            Gold = new Color(1f, 0.84f, 0.36f), Rose = new Color(0.6f, 0.06f, 0.29f), Night = new Color(0.08f, 0.04f, 0.14f);

        static readonly Color[] SlotColors =
        {
            new Color(1f, 0.49f, 0.78f), new Color(0.69f, 0.55f, 1f), new Color(1f, 0.79f, 0.24f), new Color(1f, 0.62f, 0.11f),
            new Color(0.43f, 0.76f, 1f), new Color(0.39f, 0.84f, 0.65f), new Color(1f, 0.42f, 0.35f),
        };

        static readonly string[] SlotIcons = { "cat_top", "cat_bottom", "cat_hair", "cat_head", "cat_face", "cat_back", "cat_hand" };

        void MakeBatches()
        {
            Texture second = _art.Show != null ? _art.Show : Texture2D.whiteTexture;
            _hud = new HudBatch(_art.Ui, second);
            _top = new HudBatch(_art.Ui, second);
            _over = new HudBatch(_art.Ui, second);
            for (int s = 0; s < _gemScale.Length; s++)
            {
                _gemScale[s] = 1f;
                _wornAt[s] = -9f;
            }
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

        /// <summary>The vanity mirror's frame round the screen, its bulbs, the logo in its corner.</summary>
        void DrawFrame(float w)
        {
            const float S = 168f;
            var white = Color.white;
            float th = Size("frame_t").y, bh = Size("frame_b").y, lw = Size("frame_l").x, rw = Size("frame_r").x;
            // the edges reach 8 px under the corners: a corner's outermost texels blend with the sheet's gap (a hairline at
            // each join on the TV), and the same band shows through them there
            const float Tuck = 8f;
            Stretched(_hud, "frame_t", new Rect(S - Tuck, 0f, w - 2f * S + 2f * Tuck, th), white, true);
            Stretched(_hud, "frame_b", new Rect(S - Tuck, 1080f - bh, w - 2f * S + 2f * Tuck, bh), white, true);
            Stretched(_hud, "frame_l", new Rect(0f, S - Tuck, lw, 1080f - 2f * S + 2f * Tuck), white, false);
            Stretched(_hud, "frame_r", new Rect(w - rw, S - Tuck, rw, 1080f - 2f * S + 2f * Tuck), white, false);
            Pic(_hud, "frame_tl", new Rect(0f, 0f, S, S), white);
            Pic(_hud, "frame_tr", new Rect(w - S, 0f, S, S), white);
            Pic(_hud, "frame_bl", new Rect(0f, 1080f - S, S, S), white);
            Pic(_hud, "frame_br", new Rect(w - S, 1080f - S, S, S), white);
            float t = Time.unscaledTime;
            for (int k = 0; k < 6; k++)
            {
                float y = 205f + k * 134f;
                for (int side = 0; side < 2; side++)
                {
                    float x = side == 0 ? 24f : w - 24f;
                    float twinkle = 0.78f + 0.22f * Mathf.Sin(t * 1.7f + k * 1.3f + side * 2.1f);
                    float d = (t - _chaseAt) * 10f - k;
                    float chase = d > -1f && d < 2f ? Mathf.Exp(-d * d * 1.5f) : 0f;   // a light running down the bulbs
                    float glow = Mathf.Clamp01(twinkle * 0.7f + chase * 0.7f);
                    PicAt(_hud, "bulb_glow", new Vector2(x, y), 120f + 50f * chase, new Color(1f, 0.86f, 0.6f, glow));
                    PicAt(_hud, "bulb", new Vector2(x, y), 44f, Color.Lerp(new Color(0.93f, 0.88f, 0.82f), Color.white, glow));
                }
            }
            PicAt(_hud, "logo", new Vector2(196f, 72f + Mathf.Sin(t * 1.6f) * 3f), 300f, white);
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

        /// <summary>The lacquered strip behind a column.</summary>
        void Strip(Button first, Button last)
        {
            float r = first.Radius;
            var rect = new Rect(first.Center.x - r - 17f, first.Center.y - r - 16f, 2f * r + 34f, last.Center.y - first.Center.y + 2f * r + 32f);
            NinePic(_hud, "strip", rect, 40f, 40f, Color.white);
        }

        /// <summary>A category: a jewel (its stone in the category's colour, a gold bezel, a white icon, a gloss).</summary>
        void DrawGem(Button b, bool focused)
        {
            int k = b.Index;
            bool chosen = (Slot)k == Category;
            float progress = Mathf.Max(Progress01(_left, b), Progress01(_right, b));
            float r = b.Radius * _gemScale[k] * (1f + 0.07f * progress) * Pop(b);
            var c = b.Center;
            if (chosen) PicAt(_hud, "gem_halo", c, r * 2.75f, Color.Lerp(SlotColors[k], Color.white, 0.4f), Time.unscaledTime * 25f);
            PicAt(_hud, "gem_dome", c, r * 2f, SlotColors[k]);
            PicAt(_hud, "gem_bezel", c, r * 2f, Color.white);
            PicAt(_hud, SlotIcons[k], c, r * 1.05f, Color.white);
            PicAt(_hud, "gem_shine", c, r * 2f, Color.white);
            Dwell(b.Center, r, progress, focused);
        }

        /// <summary>An item in its cameo frame (the thumbnail drawn by IMGUI in it); the worn one glows, with a gold star
        /// and its colours. After a category changes the cameos flip in one after another.</summary>
        void DrawCameo(Button b, bool focused)
        {
            int index = b.Index;
            bool worn = index >= 0 && Look.Item[(int)Category] == index;
            float progress = Mathf.Max(Progress01(_left, b), Progress01(_right, b));
            float appear = Back(Mathf.Clamp01((Time.unscaledTime - _categoryAt - (index + 1) * 0.045f) / 0.3f));
            float wornPop = worn ? Back(Mathf.Clamp01((Time.unscaledTime - _wornAt[(int)Category]) / 0.35f)) : 1f;
            float r = b.Radius * (worn ? 1.06f : 1f) * (1f + 0.07f * progress) * Mathf.LerpUnclamped(0.5f, 1f, appear) * Pop(b);
            var c = b.Center;
            if (worn) PicAt(_hud, "cameo_worn", c, r * 2.45f * wornPop, Color.white, Time.unscaledTime * 14f);
            PicAt(_hud, "cameo", c, r * 2f, Color.white);
            if (index < 0) PicAt(_hud, "none", c, r, new Color(0.55f, 0.45f, 0.62f));
            else _thumbDraws.Add((Shrink(new Rect(c.x - r, c.y - r, 2f * r, 2f * r), 0.8f), Category, index));
            if (worn)
            {
                PicAt(_top, "star_sticker", c + new Vector2(r * 0.74f, -r * 0.74f), r * 0.85f * wornPop, Color.white, -12f);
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
            float d = 15f, gap = 3f, total = n * d + (n - 1) * gap;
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
                PicAt(_top, "swatch", new Vector2(x + k * (d + gap) + d * 0.5f, y), on ? d * 1.7f : d, col);
            }
        }

        /// <summary>A hand resting on a button: a ring of little gems lighting up round it (the remote's focus: all lit).</summary>
        void Dwell(Vector2 c, float r, float progress, bool focused)
        {
            if (progress <= 0f && !focused) return;
            const int Dots = 14;
            float radius = r + 13f;
            for (int k = 0; k < Dots; k++)
            {
                float f = k / (float)Dots;
                float a = -Mathf.PI * 0.5f + f * Mathf.PI * 2f;
                bool lit = progress > 0f ? f < progress : focused;
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                PicAt(_top, "dwell_dot", p, lit ? 16f : 10f, lit ? (progress > 0f ? Gold : Color.white) : new Color(1f, 1f, 1f, 0.45f));
            }
        }

        /// <summary>An action: a charm hanging from the frame on a chain (it swings), a paper tag with its name.</summary>
        void DrawCharm(Button b, bool focused)
        {
            float progress = Mathf.Max(Progress01(_left, b), Progress01(_right, b));
            float r = b.Radius * (1f + 0.08f * progress) * Pop(b);
            float size = r * 2.35f;
            var c = b.Center + new Vector2(0f, 4f);
            float ringY = c.y - size * 0.5f + size * 0.07f;
            var anchor = new Vector2(b.Center.x, 4f);
            float angle = _swing[(int)b.Kind];
            for (float y = anchor.y; y < ringY - 3f; y += 18f)
                Pic(_hud, "chain", new Rect(anchor.x - 6.5f, y, 13f, 18.5f), Color.white, angle, anchor);
            Pic(_hud, CharmArt(b), new Rect(c.x - size * 0.5f, c.y - size * 0.5f, size, size), Color.white, angle, anchor);
            string label = b.Kind switch
            {
                Kind.Magic => DressStrings.Magic, Kind.Surprise => DressStrings.Surprise, Kind.Show => DressStrings.Show,
                Kind.Ready => DressStrings.Ready, Kind.Photo => DressStrings.Photo, Kind.Again => DressStrings.AnotherShow,
                Kind.Leave => DressStrings.BackToMirror, Kind.Remove when CanUndo => DressStrings.Undo, _ => DressStrings.RemoveAll,
            };
            float lw = WordsWidth(label, 22) + 30f;
            var tag = new Rect(b.Center.x - lw * 0.5f, b.Center.y + b.Radius * 0.95f + 2f, lw, 34f);
            NinePic(_hud, "tag", tag, 15f, 30f, Color.white);
            Words(_hud, tag, label, 22, Plum);
            Dwell(b.Center, r, progress, focused);
        }

        string CharmArt(Button b) => b.Kind switch
        {
            Kind.Magic => "charm_magic", Kind.Surprise => "charm_gift", Kind.Show or Kind.Again => "charm_show", Kind.Ready => "charm_ready",
            Kind.Photo => "charm_photo", Kind.Leave => "charm_mirror", Kind.Remove when CanUndo => "charm_undo", _ => "charm_clear",
        };

        /// <summary>The chosen category's name on a satin ribbon under the items (it drops in when the category changes).</summary>
        void CategoryRibbon(Button last)
        {
            string name = DressStrings.SlotName(Category);
            float drop = Back(Mathf.Clamp01((Time.unscaledTime - _categoryAt) / 0.35f));
            float tw = Mathf.Max(170f, WordsWidth(name, 30) + 46f);
            float cx = last.Center.x, cy = last.Center.y + last.Radius + 54f - (1f - drop) * 26f;
            Ribbon(_hud, cx, cy, tw, 1f, Color.white);
            Words(_hud, new Rect(cx - tw * 0.5f, cy - 26f, tw, 50f), name, 30, Color.white, TextAnchor.MiddleCenter, 3f, Rose);
        }

        /// <summary>A hand's pointer: a sparkling star with a glow in the hand's colour, over everything.</summary>
        void DrawCursor(Hand hand)
        {
            if (!hand.Visible) return;
            var p = hand.Position;
            float t = Time.unscaledTime;
            float pulse = 1f + 0.07f * Mathf.Sin(t * 8f);
            PicAt(_over, "glow", p, 100f * pulse, new Color(hand.Tint.r, hand.Tint.g, hand.Tint.b, 0.85f));
            PicAt(_over, "cursor_star", p, 60f, Color.white, t * 50f * (hand == _left ? -1f : 1f));
        }

        /// <summary>The title as the game opens: the logo, the tagline, how to choose (a hand on a cameo, its lights).</summary>
        void DrawIntro(float w)
        {
            float age = Time.unscaledTime - (_introUntil - 8f);
            float pop = Back(Mathf.Clamp01(age / 0.55f));
            float fade = Mathf.Clamp01((_introUntil - Time.unscaledTime) / 0.5f);
            var tint = new Color(1f, 1f, 1f, fade);
            var ink = new Color(Plum.r, Plum.g, Plum.b, fade);
            var card = new Rect(w * 0.5f - 480f, 400f, 960f, 260f);
            NinePic(_top, "tag", card, 44f, 32f, tint);
            PicAt(_top, "logo", new Vector2(w * 0.5f, 360f), 620f * Mathf.LerpUnclamped(0.55f, 1f, pop), tint, Mathf.Sin(Time.unscaledTime * 1.4f) * 2f);
            Words(_top, new Rect(card.x, 478f, card.width, 50f), DressStrings.Tagline, 30, ink);
            var hand = new Vector2(card.x + 120f, 584f);
            PicAt(_top, "cameo", hand + new Vector2(0f, 6f), 92f, tint);
            float fill = Mathf.Repeat(Time.unscaledTime / 1.4f, 1f);
            for (int k = 0; k < 12; k++)
            {
                float a = -Mathf.PI * 0.5f + k / 12f * Mathf.PI * 2f;
                bool lit = k / 12f < fill;
                PicAt(_top, "dwell_dot", hand + new Vector2(0f, 6f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 56f, lit ? 13f : 8f,
                      lit ? new Color(Gold.r, Gold.g, Gold.b, fade) : new Color(1f, 1f, 1f, 0.5f * fade));
            }
            PicAt(_top, "hand", hand + new Vector2(18f, 22f), 66f, new Color(0.98f, 0.86f, 0.78f, fade), -12f);
            Words(_top, new Rect(card.x + 200f, 548f, card.width - 240f, 40f), DressStrings.HowTo, 26, ink, TextAnchor.MiddleLeft);
            Words(_top, new Rect(card.x + 200f, 594f, card.width - 240f, 40f), DressStrings.HowToColor, 26, ink, TextAnchor.MiddleLeft);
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
            float cy = 962f + (1f - rise) * 80f;
            Ribbon(_top, w * 0.5f, cy, tw, 1f, new Color(1f, 1f, 1f, fade));
            Words(_top, new Rect(w * 0.5f - tw * 0.5f, cy - 26f, tw, 50f), _toast, 32, new Color(1f, 1f, 1f, fade), TextAnchor.MiddleCenter, 3f,
                  new Color(Rose.r, Rose.g, Rose.b, fade));
        }

        void DrawStatus(float w)
        {
            var motion = MotionSystem.Instance;
            string status = motion == null || !motion.IsConnected ? DressStrings.KeyboardHelp
                : motion.ActiveBody == null ? DressStrings.NoPlayer : null;
            if (status == null || CurrentMode == Mode.ShowWalk || CurrentMode == Mode.ShowJudges || CurrentMode == Mode.ShowIntro) return;
            float tw = WordsWidth(status, 24) + 64f;
            var r = new Rect(w * 0.5f - tw * 0.5f, 976f, tw, 46f);
            NinePic(_top, "tag", r, 18f, 30f, Color.white);
            Words(_top, r, status, 24, Plum);
        }

        /// <summary>The photo's 3-2-1 on a big pink jewel, the camera charm under it.</summary>
        void DrawCountdown(float w)
        {
            if (_countdown <= 0f) return;
            int n = Mathf.CeilToInt(_countdown);
            float frac = _countdown - Mathf.Floor(_countdown);
            float s = Mathf.LerpUnclamped(1f, 1.3f, frac * frac);
            var c = new Vector2(w * 0.5f, 410f);
            PicAt(_top, "gem_dome", c, 230f * s, new Color(1f, 0.49f, 0.78f));
            PicAt(_top, "gem_bezel", c, 230f * s, Color.white);
            PicAt(_top, "gem_shine", c, 230f * s, Color.white);
            PicAt(_top, "charm_photo", c + new Vector2(0f, 150f * s), 120f, Color.white);
            Words(_top, new Rect(c.x - 150f, c.y - 90f, 300f, 180f), n.ToString(), 120, Color.white, TextAnchor.MiddleCenter, 5f, Plum, s);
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
        /// theme (a burst behind it), then the minute to dress for it.</summary>
        void DrawRoulette(float w)
        {
            float time = _modeTime;
            Pic(_hud, "white", new Rect(0f, 0f, w, 1080f), new Color(Night.r, Night.g, Night.b, 0.6f * Mathf.Clamp01(time / 0.3f)));
            float drop = Back(Mathf.Clamp01(time / 0.45f));
            float ty = 150f - (1f - drop) * 110f;
            Ribbon(_hud, w * 0.5f, ty, 520f, 1.3f, Color.white);
            Words(_hud, new Rect(w * 0.5f - 320f, ty - 38f, 640f, 76f), DressStrings.ShowTitle, 56, Color.white, TextAnchor.MiddleCenter, 4f, Rose);
            float p = RouletteAt(time);
            bool landed = time >= RouletteLands;
            float landAge = time - RouletteLands;
            int chosen = Mathf.RoundToInt(RouletteAt(RouletteLands));
            var middle = new Vector2(w * 0.5f, 520f);
            if (landed) PicAt(_hud, "burst", middle, 760f * Back(Mathf.Clamp01(landAge / 0.4f)), Color.white, landAge * 12f);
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
            string theme2 = DressStrings.ThemeIs(DressStrings.ThemeName(ShowTheme));
            float tw = WordsWidth(theme2, 40) + 60f;
            float ry = 790f + (1f - rise) * 60f;
            Ribbon(_hud, w * 0.5f, ry, tw, 1.15f, Color.white);
            Words(_hud, new Rect(w * 0.5f - tw * 0.5f, ry - 32f, tw, 60f), theme2, 40, Color.white, TextAnchor.MiddleCenter, 3f, Rose);
            float hint = Mathf.Clamp01((landAge - 0.6f) / 0.3f);
            if (hint > 0f)
            {
                PicAt(_hud, "stopwatch", new Vector2(w * 0.5f - 300f, 908f), 96f, new Color(1f, 1f, 1f, hint));
                Words(_hud, new Rect(w * 0.5f - 240f, 884f, 640f, 50f), DressStrings.DressFor(Mathf.RoundToInt(dressSeconds)), 28,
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
            Words(_hud, new Rect(rx - tw * 0.5f, 904f, tw, 50f), name, 32, Color.white, TextAnchor.MiddleCenter, 3f, Rose);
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

        /// <summary>The stage behind the runway, the judges and the results: spotlights from the top corners onto the
        /// player, velvet curtains (closed at first, then drawn aside), a swagged valance, the audience along the bottom
        /// (heads bobbing, phones up) with camera flashes.</summary>
        void DrawStage(float w)
        {
            float t = Time.unscaledTime;
            bool walk = CurrentMode == Mode.ShowWalk;
            float open = walk ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_modeTime - 0.15f) / 1.05f)) : 1f;
            float sweep = Mathf.Sin(t * 0.7f) * 7f;
            string hide = PerfSwitches.Get("stagehide");   // PerfLab: spots,audience,curtains,valance left out (their price)
            if (!hide.Contains("spots"))
            {
                Spot(new Vector2(w * 0.2f, -60f), 27f + sweep, open);
                Spot(new Vector2(w * 0.8f, -60f), -27f - sweep, open);
            }
            if (CurrentMode != Mode.ShowResults && !hide.Contains("audience"))
            {
                float bob = Mathf.Abs(Mathf.Sin(t * 4.2f)) * 5f;
                for (float x = -140f; x < w; x += 1000f) Pic(_hud, "audience", new Rect(x, 1080f - 214f + 24f, 1000f, 215f), new Color(0.62f, 0.55f, 0.72f));
                for (float x = -40f; x < w; x += 1000f) Pic(_hud, "audience", new Rect(x, 1080f - 176f + 26f - bob, 1000f, 215f), Color.white);
            }
            Flashes();
            float cw = Mathf.Lerp(w * 0.5f + 60f, 280f, open);
            if (!hide.Contains("curtains"))
            {
                Pic(_hud, "curtain", new Rect(-10f, -30f, cw, 1150f), Color.white);
                Pic(_hud, "curtain", new Rect(w + 10f, -30f, -cw, 1150f), Color.white);
            }
            if (!hide.Contains("valance"))
                for (float x = -30f; x < w; x += 288f) Pic(_hud, "valance", new Rect(x, -8f, 300f, 176f), Color.white);
        }

        void Spot(Vector2 from, float degrees, float alpha)
        {
            if (alpha <= 0.01f) return;
            float len = 1350f, width = len * 160f / 560f;
            var tint = new Color(1f, 0.92f, 0.8f, 0.26f * alpha);
            if (!FindArt("spot", out var uv, out bool show)) return;
            // only the beam's cone, not its rectangle: in the 160 x 560 art (hud_art.py spot()) what shows lies within 8 px
            // of the middle at the top and 73 px at row 528, nothing below; 45 % of the rectangle. The beams were 7.5 ms of
            // the runway's frame at the hot box's 200 MHz (2026-11-24); drawn as their cone the runway ran 12.1 -> 12.6 fps.
            const float CellW = 160f, CellH = 560f, TopHalf = 8f, FootHalf = 73f, Foot = 528f;
            float a = -degrees * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            Vector2 P(float px, float py)   // a point of the art (px from its middle, py down from its top) on the screen
            {
                float x = px / CellW * width, y = py / CellH * len;
                return new Vector2(from.x + x * cos - y * sin, from.y + x * sin + y * cos);
            }
            Vector2 T(float px, float py) => new Vector2(uv.center.x + px / CellW * uv.width, uv.yMax - py / CellH * uv.height);
            _hud.Corners(P(-TopHalf, 0f), P(TopHalf, 0f), P(FootHalf, Foot), P(-FootHalf, Foot),
                         T(-TopHalf, 0f), T(TopHalf, 0f), T(FootHalf, Foot), T(-FootHalf, Foot), tint, show);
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
            Pic(_hud, "pose_card", Rc(c, 260f * bob, 330f * bob), _poseDone ? new Color(1f, 0.93f, 0.7f) : Color.white);
            PicAt(_hud, "pose2_" + PoseKey(pose), c + new Vector2(0f, -8f), 226f * bob, Color.white);
            for (int k = 0; k < Poses.Length; k++)
            {
                bool done = k < PoseIndex || (k == PoseIndex && _poseDone);
                PicAt(_hud, done ? "star_full" : "star_empty", new Vector2(c.x - 40f + k * 40f, c.y - 186f * bob), 36f, Color.white);
            }
            string poseName = DressStrings.PoseName(pose);
            float tw = Mathf.Max(230f, WordsWidth(poseName, 30) + 46f);
            Ribbon(_hud, c.x, c.y + 205f, tw, 1f, Color.white);
            Words(_hud, new Rect(c.x - tw * 0.5f, c.y + 179f, tw, 50f), poseName, 30, Color.white, TextAnchor.MiddleCenter, 3f, Rose);
            float meter = _poseDone ? 1f : PoseMeter;
            for (int i = 0; i < 10; i++)
            {
                bool lit = i < Mathf.RoundToInt(meter * 10f);
                PicAt(_hud, "dwell_dot", new Vector2(c.x - 108f + i * 24f, c.y + 262f), lit ? 19f : 12f, lit ? Gold : new Color(1f, 1f, 1f, 0.45f));
            }
            var bc = new Vector2(w * 0.5f, 214f);
            if (_poseDone)
            {
                bool good = PoseScores[PoseIndex] >= 0.75f;
                string text = good ? (PoseIndex % 2 == 0 ? DressStrings.Beautiful : DressStrings.Wonderful) : DressStrings.NeverMind;
                float pop = Back(Mathf.Clamp01((_modeTime - _poseDoneAt) / 0.3f));
                if (good) PicAt(_top, "burst", bc, 540f * pop, Color.white, Mathf.Sin(t * 2f) * 4f);
                Words(_top, Rc(bc, 560f, 120f), text, 64, good ? Plum : Color.white, TextAnchor.MiddleCenter, 4f, good ? Color.white : Plum, pop);
            }
            else if (_modeTime < 2.8f && PoseIndex == 0)
            {
                float pop = Back(Mathf.Clamp01((_modeTime - 1.2f) / 0.3f));
                Ribbon(_top, bc.x, bc.y, 440f * pop, 1.3f * pop, Color.white);
                Words(_top, Rc(bc + new Vector2(0f, -6f), 520f, 90f), DressStrings.OnStage, 56, Color.white, TextAnchor.MiddleCenter, 4f, Rose, pop);
            }
        }

        /// <summary>The judges: their desk across the bottom with their names, the 3D judges behind it (DressJudges), each
        /// raising a paddle with their stars in turn, then their remark in a speech bubble.</summary>
        void DrawJudges(float w)
        {
            float t = Time.unscaledTime;
            float drop = Back(Mathf.Clamp01(_modeTime / 0.4f));
            float ty = 150f - (1f - drop) * 100f;
            Ribbon(_hud, w * 0.5f, ty, 520f, 1.2f, Color.white);
            Words(_hud, new Rect(w * 0.5f - 320f, ty - 34f, 640f, 66f), DressStrings.JudgesSay, 42, Color.white, TextAnchor.MiddleCenter, 3f, Rose);
            float rise = Back(Mathf.Clamp01(_modeTime / 0.5f));
            float dw = 1472f, dh = 230f, top = 1080f - dh + 10f + (1f - rise) * 260f;
            bool threeD = _judges != null && _judges.HasJudges;
            for (int j = 0; j < 3; j++)
            {
                if (threeD) continue;
                // without the 3D judges (a build without the chibis): their faces over the desk
                float px = w * 0.5f + (j - 1) * DressJudges.Spacing;
                string[] faces = { "judge_cat", "judge_bunny", "judge_dino" };
                PicAt(_hud, faces[j], new Vector2(px, top - 90f + Mathf.Sin(t * 2f + j) * 4f), 230f, Color.white);
            }
            Pic(_hud, "desk", new Rect(w * 0.5f - dw * 0.5f, top, dw, dh), Color.white);
            for (int j = 0; j < 3; j++)
            {
                float px = w * 0.5f + (j - 1) * DressJudges.Spacing;
                Words(_hud, Rc(new Vector2(px, top + 108f), 230f, 48f), DressStrings.JudgeName((Judge)j), 30, Gold);
                if (Verdicts == null || j >= Verdicts.Length) continue;
                var v = Verdicts[j];
                float score = JudgeStart + j * JudgeGap + JudgeThink;
                float since = _modeTime - score;
                if (since < 0f) continue;
                // the paddle: its stick's end in the hand, swaying a little
                float raised = Mathf.SmoothStep(0f, 1f, since / 0.3f);
                var hand = threeD ? _judges.PaddleAt(j, out raised) : new Vector2(px + 110f, top - 40f - 120f * raised);
                float size = 150f;
                float tilt = Mathf.Sin(since * 3f + j) * 4f + (j - 1) * 7f;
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
        /// new magic fabric, and the next show or back to the mirror (charms at the top).</summary>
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
                Words(_over, new Rect(photo.x + 14f * k, photo.y + 150f * k, cw - 28f * k, 40f * k), DressStrings.CoverIssue(DressStrings.ThemeName(ShowTheme)), 26,
                      Color.white, TextAnchor.MiddleRight, 3f, Rose, k);
                // the stars on a sticker in the top left corner (the judges' words run along the bottom)
                var sticker = new Vector2(photo.x + 92f * k, photo.y + 236f * k);
                PicAt(_over, "burst", sticker, 200f * k, Color.white, -10f);
                Words(_over, Rc(sticker + new Vector2(-22f * k, -2f * k), 110f * k, 80f * k), ShowStars.ToString(), 50, Plum, TextAnchor.MiddleCenter, 0f, null, k);
                PicAt(_over, "star_full", sticker + new Vector2(40f * k, -2f * k), 38f * k, Color.white);
                if (Verdicts != null)
                    for (int j = 0; j < Verdicts.Length; j++)
                        Words(_over, new Rect(photo.x + 18f * k, photo.yMax - (170f - j * 38f) * k, cw - 36f * k, 34f * k),
                              DressStrings.RemarkText(Verdicts[j].Remark, ShowTheme), 22, Color.white, TextAnchor.MiddleLeft, 3f, Plum, k);
                PicAt(_over, "barcode", new Vector2(photo.xMax - 52f * k, photo.yMax - 34f * k), 76f * k, Color.white);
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
            if (LastPhoto != null && age > 1.6f)
                Words(_hud, Rc(side + new Vector2(0f, 560f), 560f, 40f), DressStrings.PhotoSaved(_photoCount), 24, Color.white, TextAnchor.MiddleCenter, 3f, Plum);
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
                PicAt(_hud, "glow", c + new Vector2(0f, -60f * rise), 360f * rise, new Color(1f, 0.9f, 0.6f, 0.8f));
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

        /// <summary>The HUD's own motion (from Animate): the chosen jewel grows, the charms swing (a damped pendulum, a
        /// breath of air, nudged as a hand arrives, thrown when pressed), the stage's flashes, the hands' sparkle trails.</summary>
        void AnimateHud(float dt)
        {
            float t = Time.unscaledTime;
            for (int s = 0; s < _gemScale.Length; s++)
                _gemScale[s] = Mathf.Lerp(_gemScale[s], (Slot)s == Category ? 1.12f : 1f, 1f - Mathf.Exp(-dt / 0.07f));
            for (int k = 0; k < _swing.Length; k++)
            {
                float air = Mathf.Sin(t * 1.1f + k * 1.7f) * 1.5f;
                _swingSpeed[k] += (-(_swing[k] - air) * 42f - _swingSpeed[k] * 3f) * dt;
                _swing[k] += _swingSpeed[k] * dt;
            }
            Nudge(_left, ref _hoverLeft);
            Nudge(_right, ref _hoverRight);
            if ((CurrentMode == Mode.ShowWalk && _modeTime > 1f) || CurrentMode == Mode.ShowJudges)
            {
                if (t >= _nextFlash)
                {
                    Flash();
                    _nextFlash = t + Random.Range(0.12f, 0.6f);
                }
            }
            if (_left.Visible) _fx.Trail(0, ToWorldGui(_left.Position), _left.Tint, dt);
            if (_right.Visible) _fx.Trail(1, ToWorldGui(_right.Position), _right.Tint, dt);
        }

        void Nudge(Hand hand, ref Button last)
        {
            if (hand.Hover != last && hand.Hover != null && hand.Hover.Kind != Kind.Slot && hand.Hover.Kind != Kind.Item)
                _swingSpeed[(int)hand.Hover.Kind] += (hand.Position.x < hand.Hover.Center.x ? -1f : 1f) * 70f;
            last = hand.Hover;
        }

        /// <summary>A button was pressed: it pops, a charm is thrown into a swing, sparkles burst from it.</summary>
        void OnPressed(Button b)
        {
            _popped = b;
            _poppedAt = Time.unscaledTime;
            if (b.Kind != Kind.Slot && b.Kind != Kind.Item) _swingSpeed[(int)b.Kind] += (Random.value < 0.5f ? -1f : 1f) * 170f;
            var colour = b.Kind == Kind.Slot ? SlotColors[b.Index] : Gold;
            _fx?.ScreenBurst(ToWorldGui(b.Center), colour);
        }

        /// <summary>A whole new look (Surprise): a magical-girl transformation, light rising up the body with sparkles
        /// spiralling round it, the pieces popping in as it passes (DressFx), the bulbs chasing.</summary>
        void Transformation()
        {
            _transformAt = _chaseAt = Time.unscaledTime;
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
            b.Nine(r, corner, uv, new Vector2(sheetCorner / tex.width, sheetCorner / tex.height), tint, true, !show);
        }

        /// <summary>A satin ribbon with a band <paramref name="band"/> wide centred at (<paramref name="cx"/>,
        /// <paramref name="cy"/>): its two ends (96 x 112 px, the band 38 px in from their outer edge, its middle 47.6 px
        /// from their top) and the band stretched between them.</summary>
        void Ribbon(HudBatch b, float cx, float cy, float band, float k, Color tint)
        {
            float mw = Mathf.Max(0f, band - 116f * k);
            float x0 = cx - 38f * k - (mw + 116f * k) * 0.5f, top = cy - 47.6f * k;
            Pic(b, "ribbon_l", new Rect(x0, top, 96f * k, 112f * k), tint);
            if (mw > 0f) Stretched(b, "ribbon_mid", new Rect(x0 + 96f * k, top, mw, 112f * k), tint, true);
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

        /// <summary>An item's picture, coloured like it would be worn (Tundu/Outfit on the thumbnail sheet).</summary>
        void DrawThumb(Rect r, Slot slot, int index)
        {
            var item = DressCatalog.Items[(int)slot][index];
            int color = Look.Item[(int)slot] == index ? Look.ColorOf(slot) : item.Colors[0];
            DressCatalog.Rgb(color, out float cr, out float cg, out float cb);
            var uv = _art.ThumbRect(item.Id);
            _thumbMaterial.SetVector("_Tint", new Vector4(cr, cg, cb, 1f));
            Graphics.DrawTexture(r, _art.Thumbs, uv, 0, 0, 0, 0, Color.white, _thumbMaterial);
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
