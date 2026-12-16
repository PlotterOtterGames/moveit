using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Boxing
{
    /// <summary>
    /// Superboks!'s screens (2026-11-19 overhaul), on a 1080-high virtual screen, their pictures from tools/boxing's sheet
    /// in one draw (<see cref="HudBatch"/>), words in it too (IMGUI only for what the batch can't: the portraits, words with
    /// a ★):
    /// <list type="bullet">
    /// <item><b>the fight</b>: each boxer's face in a ring (the hero's blue, the opponent's red) beside its health in ten
    /// segments (Wii Sports Boxing's pie made a bar) and its knockdowns; the round and the clock in the middle; the super's
    /// power by a glove, bottom left (full: the little figure with both arms up); the calls in the lower third; the
    /// referee's count; a red flash when hit, speed lines on a dodge;</item>
    /// <item><b>the intro</b>: the stage's name, then the two faces and "VS";</item>
    /// <item><b>the map</b>: the title, the chosen fight (its stage, the opponent, what beats it, its stars), the rows, the
    /// climb's four places with their fights, the moves, what starts it;</item>
    /// <item><b>the results</b>: won or lost, how, the stars, the punches, what it opened.</item>
    /// </list>
    /// </summary>
    public sealed partial class BoxingGame
    {
        static readonly Color Night = SportHud.Night;
        static readonly Color Cream = new Color(1f, 0.95f, 0.86f);

        enum HudPass { All, Pictures, Words }
        HudPass _pass;
        HudBatch _hudBatch;
        Dictionary<string, Rect> _ui;
        Vector2 _uvPx;

        bool MakeHudBatch()
        {
            if (_hudBatch != null) return true;
            if (art.sheet == null || art.sheetJson == null) return false;
            _ui = BoxingFx.Sheet(art.sheetJson);
            _uvPx = new Vector2(1f / art.sheet.width, 1f / art.sheet.height);
            // the faces' atlas the batch's second texture (in their true colours on the box)
            _hudBatch = new HudBatch(art.sheet, _portraits != null ? (Texture)_portraits.Atlas : art.sheet);
            _letters = new BoxingLettering(art.sheetJson);
            _letterQuad = LetterQuad;
            return true;
        }

        BoxingLettering _letters;
        System.Action<Rect, Rect, Color, float> _letterQuad;
        static readonly Color CardNavy = new Color(0.13f, 0.15f, 0.33f);

        void LetterQuad(Rect r, Rect uv, Color c, float degrees)
        {
            if (_pass == HudPass.Pictures) _hudBatch.Image(r, uv, c, degrees);
            else if (_pass == HudPass.All)
            {
                var old = GUI.color;
                GUI.color = c;
                GUI.DrawTextureWithTexCoords(r, art.sheet, uv);
                GUI.color = old;
            }
        }

        /// <summary>Words in our comic lettering (tools/boxing/lettering.py), capitals <paramref name="cap"/> high, their
        /// middle at <paramref name="at"/>.y: the white set tinted, or the gold set as it is. Into the batch (IMGUI's
        /// textures when not batching); before the sheet has its glyphs, the batch's own words.</summary>
        void Letters(string text, Vector2 at, float cap, Color tint, BoxingLettering.Align align = BoxingLettering.Align.Center,
                     bool gold = false, float age = -1f, float bounce = 0f, float wave = 0f, float tilt = 0f)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (_letters == null || !_letters.Ready)
            {
                var anchor = align == BoxingLettering.Align.Left ? TextAnchor.MiddleLeft : align == BoxingLettering.Align.Right ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
                float half = 1400f;
                float x = align == BoxingLettering.Align.Left ? at.x : align == BoxingLettering.Align.Right ? at.x - 2f * half : at.x - half;
                Words(new Rect(x, at.y - cap, 2f * half, cap * 2f), text, Mathf.RoundToInt(cap * 1.25f), gold ? Sun : tint, anchor, 3f);
                return;
            }
            if (_pass == HudPass.Words) return;
            _letters.Draw(text, at, cap, tint, align, gold, _letterQuad, age, bounce, wave, Time.time, -1f, tilt);
        }

        /// <summary>The comic card (the polish of 2026-12-07): the sheet's card in nine pieces (a thick ink outline, a lit
        /// top edge, a shaded bottom), tinted, over a soft offset shadow.</summary>
        void Card(Rect r, Color tint, float corner = 24f, bool shadow = true)
        {
            if (shadow) Panel(new Rect(r.x + 7f, r.y + 9f, r.width, r.height), new Color(0f, 0f, 0.03f, 0.38f * tint.a), corner);
            if (!_ui.TryGetValue("card", out var uv)) { Panel(r, tint, corner); return; }
            var border = new Vector2(40f * _uvPx.x, 40f * _uvPx.y);
            if (_pass == HudPass.Pictures) _hudBatch.Nine(r, Mathf.Min(corner, Mathf.Min(r.width, r.height) * 0.5f), uv, border, tint, fromSheet: true);
            else if (_pass == HudPass.All) SportHud.Rounded(r, tint, corner);
        }

        static Color Navy(float a) => new Color(CardNavy.r, CardNavy.g, CardNavy.b, a);

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;   // nothing here takes input: only the repaint draws
            float w = GameHud.Begin();
            if (!MakeHudBatch()) return;
            bool batch = PerfSwitches.Get("hudbatch") != "0";
            if (batch)
            {
                _hudBatch.Clear();
                _pass = HudPass.Pictures;
                Screens(w);
                _hudBatch.Draw(GUI.matrix);
                _pass = HudPass.Words;
            }
            else _pass = HudPass.All;
            Screens(w);
            _pass = HudPass.All;
        }

        void Screens(float w)
        {
            if (_drillStage != DrillStage.None)
            {
                DrawDrill(w);
                return;
            }
            switch (Current)
            {
                case Phase.Waiting: DrawMap(w); break;
                case Phase.Intro: DrawIntro(w); break;
                case Phase.Fight: DrawFight(w); break;
                case Phase.Result: DrawResult(w); break;
            }
        }

        // ------------------------------------------------------------------ pieces

        /// <summary>A picture from the sheet (the batch pass), or IMGUI's when not batching.</summary>
        void Pic(string name, Rect r, Color tint, float degrees = 0f)
        {
            if (!_ui.TryGetValue(name, out var uv)) return;
            if (_pass == HudPass.Pictures) _hudBatch.Image(r, uv, tint, degrees);
            else if (_pass == HudPass.All)
            {
                var old = GUI.color;
                GUI.color = tint;
                GUI.DrawTextureWithTexCoords(r, art.sheet, uv);
                GUI.color = old;
            }
        }

        /// <summary>A rounded panel (the sheet's in nine pieces).</summary>
        void Panel(Rect r, Color tint, float corner = 24f)
        {
            if (!_ui.TryGetValue("panel", out var uv)) return;
            var border = new Vector2(40f * _uvPx.x, 40f * _uvPx.y);
            if (_pass == HudPass.Pictures) _hudBatch.Nine(r, Mathf.Min(corner, Mathf.Min(r.width, r.height) * 0.5f), uv, border, tint, fromSheet: true);
            else if (_pass == HudPass.All) SportHud.Rounded(r, tint, corner);
        }

        /// <summary>Words into the batch, or IMGUI's: when not batching, and words with a ★.</summary>
        void Words(Rect r, string text, int size, Color colour, TextAnchor anchor, float outline, bool imgui = false, float grow = 1f)
        {
            imgui |= text.IndexOf('★') >= 0;
            if (_pass == HudPass.Pictures) { if (!imgui) SportHud.Text(_hudBatch, r, text, size, colour, anchor, outline, grow: grow); }
            else if (_pass == HudPass.All || imgui) SportHud.Text(r, text, Mathf.RoundToInt(size * grow), colour, anchor, outline);
        }

        /// <summary>A boxer's face in its ring (IMGUI: a render texture can't join the batch).</summary>
        void Face(Vector2 centre, float radius, int index, Color ring)
        {
            Pic("disc", new Rect(centre.x - radius, centre.y - radius, radius * 2f, radius * 2f), new Color(Night.r, Night.g, Night.b, 0.92f));
            Pic("ring", new Rect(centre.x - radius * 1.12f, centre.y - radius * 1.12f, radius * 2.24f, radius * 2.24f), ring);
            var r = new Rect(centre.x - radius * 0.94f, centre.y - radius * 0.94f, radius * 1.88f, radius * 1.88f);
            if (_portraits != null && _portraits.Has(index))
            {
                var uv = Portraits.Uv(index);
                var tint = new Color(1f, 1f, 1f, ring.a);
                if (_pass == HudPass.Pictures) _hudBatch.Picture(r, uv, tint, true, 0f, r.center);
                else if (_pass == HudPass.All)
                {
                    var old = GUI.color;
                    GUI.color = HudBatch.Tint(tint);
                    GUI.DrawTextureWithTexCoords(r, _portraits.Atlas, uv);
                    GUI.color = old;
                }
                return;
            }
            // before the atlas has it (or without its shader): IMGUI's picture as before
            if (_pass == HudPass.Pictures) return;
            var tex = _portraits?[index];
            if (tex == null || portraitMaterial == null) return;
            Graphics.DrawTexture(r, tex, portraitMaterial);
        }

        // ------------------------------------------------------------------ the fight

        void DrawFight(float w)
        {
            if (_bout == null) return;
            // Wii's screen, smaller still (2026-12-14, the user: "cleaner, simpler and less is more"): each boxer's face,
            // name and one slim health bar in the top corners, the clock between them; nothing else while they box (the
            // super's power shows as the hero's gloves glowing). The count over whoever is down, the round's and the
            // fight's call.
            DrawPlates(w);
            DrawClock(w);
            if (_bout.Phase == BoutPhase.Down) DrawCount(w);
            DrawCalls(w);
            if (_pass == HudPass.Pictures) return;
            if (_paused) PlayerGate.DrawPaused(w, _input);
            else if (!UsingKeys) PlayerGate.DrawEdgeWarning(w, _input, 880f);
        }

        /// <summary>The two boxers' plates: the face, the name, the health as one bar whose lost part trails off (a hit
        /// you can read at a glance), a star a knockdown.</summary>
        void DrawPlates(float w)
        {
            var o = _bout.Opponent;
            Plate(new Vector2(84f, 78f), false, BoxingStrings.Hero, _bout.HeroHealth / Bout.HeroMax, _bout.HeroKnockdowns, Sky, 0);
            Plate(new Vector2(w - 84f, 78f), true, o.Name.ToUpperInvariant(), _bout.Health / _bout.MaxHealth, _bout.Knockdowns, Coral, 1);
        }

        readonly float[] _trail = { 1f, 1f };

        void Plate(Vector2 face, bool right, string name, float health, int downs, Color colour, int index)
        {
            const float barW = 400f, barH = 24f;
            float dir = right ? -1f : 1f;
            float x0 = face.x + dir * 62f;
            var bar = right ? new Rect(x0 - barW, 74f, barW, barH) : new Rect(x0, 74f, barW, barH);
            Panel(new Rect(bar.x - 6f, bar.y - 6f, bar.width + 12f, bar.height + 12f), Navy(0.82f), (barH + 12f) * 0.5f);
            Face(face, 48f, index, colour);
            Letters(name, new Vector2(x0 + dir * 4f, 46f), 24f, Color.white, right ? BoxingLettering.Align.Right : BoxingLettering.Align.Left);
            health = Mathf.Clamp01(health);
            // the lost part waits a moment, then drains to the health (Wii's meters do the same)
            ref float trail = ref _trail[index];
            if (health > trail || _bout.Phase == BoutPhase.Rest) trail = health;
            else trail = Mathf.MoveTowards(trail, health, Time.unscaledDeltaTime * 0.6f);
            bool low = health < 0.3f;
            var c = low && Mathf.Repeat(Time.time, 0.6f) < 0.3f ? Color.Lerp(colour, Color.white, 0.4f) : colour;
            Rect Fill(float k) => right ? new Rect(bar.xMax - barW * k, bar.y, barW * k, barH) : new Rect(bar.x, bar.y, barW * k, barH);
            if (trail > health + 0.004f) Panel(Fill(trail), new Color(1f, 0.95f, 0.85f, 0.85f), barH * 0.5f);
            if (health > 0.004f)
            {
                var f = Fill(Mathf.Max(health, barH / barW));
                Panel(f, c, barH * 0.5f);
                Panel(new Rect(f.x + 8f, f.y + 4f, Mathf.Max(0f, f.width - 16f), 7f), new Color(1f, 1f, 1f, 0.3f), 3.5f);
            }
            for (int i = 0; i < downs && i < 6; i++)
                Pic("star", new Rect(right ? bar.xMax - 26f - i * 28f : bar.x + i * 28f, bar.yMax + 12f, 24f, 24f), Sun);
        }

        int _clockSecs = -1;
        string _clockText = "";

        /// <summary>The round and its clock between the plates, small.</summary>
        void DrawClock(float w)
        {
            var r = new Rect(w / 2f - 78f, 26f, 156f, 84f);
            Card(r, Navy(0.88f), 28f);
            Letters(BoxingStrings.Round(_bout.Round), new Vector2(r.center.x, r.y + 22f), 16f, Sun);
            int secs = Mathf.CeilToInt(_bout.RoundClock);
            if (secs != _clockSecs)
            {
                _clockSecs = secs;
                _clockText = $"{secs / 60}:{secs % 60:00}";
            }
            bool hurry = secs <= 10 && _bout.Phase == BoutPhase.Fighting;
            Letters(_clockText, new Vector2(r.center.x, r.y + 58f), 36f, hurry ? Coral : Color.white, wave: hurry ? 0.04f : 0f);
        }

        /// <summary>The referee's count, big, on a burst over whoever is down (the side shots show the opponent on the
        /// screen's left, the hero on its right); the hero down: get up by punching (a bar of the punches needed).</summary>
        void DrawCount(float w)
        {
            if (_bout.Count > 0)
            {
                float since = (_bout.PhaseTime - Bout.FallTime) % (_bout.DownFighter == 0 ? _bout.Level.HeroCountInterval : BoxingLevel.CountInterval);
                float pop = Mathf.Lerp(1.25f, 1f, Mathf.Clamp01(since / 0.15f));
                var c = _bout.DownFighter == 0 ? Coral : Sun;
                float cx = _bout.DownFighter == 0 ? w * 0.7f : w * 0.3f;
                Pic("burst", new Rect(cx - 140f * pop, 340f - 140f * pop, 280f * pop, 280f * pop), new Color(c.r, c.g, c.b, 0.85f), Time.time * 20f);
                Letters(_bout.Count.ToString(), new Vector2(cx, 340f), 120f * pop, Color.white, gold: _bout.DownFighter == 1);
            }
            // under the hero on the canvas (the side shot shows it lying across the screen's middle): get up, punching (the
            // figure punching, the bar filling with the punches)
            if (_bout.DownFighter != 0) return;
            Letters(BoxingStrings.GetUp, new Vector2(w / 2f, 840f), 84f, Color.white, wave: 0.04f);
            var r = new Rect(w / 2f - 300f, 936f, 600f, 46f);
            Pic("punch", new Rect(r.x - 118f, r.y - 37f, 120f, 120f), Color.white);
            Panel(r, new Color(Night.r, Night.g, Night.b, 0.88f), 24f);
            float k = _bout.GetUpNeeded > 0 ? Mathf.Clamp01(_bout.GetUpProgress / (float)_bout.GetUpNeeded) : 0f;
            if (k > 0.02f) Panel(new Rect(r.x + 6f, r.y + 6f, Mathf.Max(36f, (r.width - 12f) * k), r.height - 12f), Color.Lerp(Coral, Leaf, k), 18f);
        }

        void DrawCalls(float w)
        {
            // one call at a time, the newest that has started, in the lower third over the see-through hero: the opponent's
            // face (its wind-ups) stays clear
            int newest = -1;
            for (int i = 0; i < _calls.Count; i++)
                if (Time.time >= _calls[i].at && (newest < 0 || _calls[i].at >= _calls[newest].at)) newest = i;
            if (newest < 0) return;
            var c = _calls[newest];
            float age = Time.time - c.at;
            float pop = age < 0.12f ? Mathf.Lerp(0.5f, 1.12f, age / 0.12f) : age < 0.22f ? Mathf.Lerp(1.12f, 1f, (age - 0.12f) / 0.1f) : 1f;
            float fade = Mathf.Clamp01((c.life - age) / 0.25f);
            // before the bell's fight, in the middle; in the fight, low over the see-through hero (the opponent's arms, its
            // wind-ups, stay clear)
            float y = _bout != null && _bout.Phase == BoutPhase.Starting || Current == Phase.Intro ? 420f : 790f;
            if (c.size >= 140)
                Pic("burst", new Rect(w / 2f - 260f * pop, y - 170f * pop + 40f, 520f * pop, 340f * pop), new Color(c.colour.r, c.colour.g, c.colour.b, 0.5f * fade));
            var col = Color.white;
            col.a = fade;
            bool gold = Mathf.Abs(c.colour.r - Sun.r) + Mathf.Abs(c.colour.g - Sun.g) + Mathf.Abs(c.colour.b - Sun.b) < 0.05f;
            Letters(c.text, new Vector2(w / 2f, y - 20f + c.size * 0.65f), c.size * 0.8f * pop, col, gold: gold, age: age, bounce: 0.025f);
            if (!string.IsNullOrEmpty(c.sub))
            {
                var sub = c.colour;
                sub.a = fade;
                Words(new Rect(0f, y + c.size * 1.05f, w, 60f), c.sub, 44, sub, TextAnchor.MiddleCenter, 4f);
            }
        }

        // ------------------------------------------------------------------ the intro

        void DrawIntro(float w)
        {
            var o = Campaign.Opponent(SelectedFight);
            float t = _phaseTime;
            if (t < 1.5f)
            {
                // the place: its name and its line, its icon
                float a = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((1.5f - t) / 0.25f);
                var c = new Color(1f, 1f, 1f, a);
                Pic(StageIcon(o.Stage), new Rect(w / 2f - 70f, 90f, 140f, 140f), c);
                Letters(BoxingStrings.Stage(o.Stage), new Vector2(w / 2f, 295f), 82f, new Color(1f, 1f, 1f, a), gold: true, age: t, bounce: 0.025f);
                return;
            }
            if (t > 3.2f) return;
            // the two faces, "VS", the names
            float u = Mathf.Clamp01((t - 1.5f) / 0.25f) * Mathf.Clamp01((3.2f - t) / 0.25f);
            float slide = (1f - Mathf.Clamp01((t - 1.5f) / 0.3f)) * 400f;
            var white = new Color(1f, 1f, 1f, u);
            Face(new Vector2(260f - slide, 760f), 120f, 0, new Color(Sky.r, Sky.g, Sky.b, u));
            Face(new Vector2(w - 260f + slide, 760f), 120f, 1, new Color(Coral.r, Coral.g, Coral.b, u));
            Pic("vs", new Rect(w / 2f - 130f, 660f, 260f, 225f), white, Mathf.Sin(t * 6f) * 4f);
            Letters(BoxingStrings.Hero, new Vector2(260f - slide, 920f), 36f, new Color(Sky.r * 0.4f + 0.6f, Sky.g * 0.4f + 0.6f, 1f, u));
            Letters(o.Name, new Vector2(w - 260f + slide, 920f), 38f, white);
            if (!string.IsNullOrEmpty(o.Title))
                Letters(o.Title, new Vector2(w - 260f + slide, 968f), 24f, white, gold: true);
        }

        static string StageIcon(int stage) => stage switch { 0 => "stage_gym", 1 => "stage_roof", 2 => "stage_mountain", _ => "stage_stars" };

        // ------------------------------------------------------------------ the map

        void DrawMap(float w)
        {
            if (DrillChosen)
            {
                DrawDrillMap(w);
                return;
            }
            var o = Campaign.Opponent(SelectedFight);
            // the title
            Letters(BoxingStrings.Title, new Vector2(62f, 88f), 86f, Color.white, BoxingLettering.Align.Left, gold: true, wave: 0.015f);
            DrawClimb(w);
            // the chosen fight: its place, the opponent, the stars (no tip: the opponent shows how it fights)
            var card = new Rect(50f, 170f, 680f, 150f);
            Card(card, Navy(0.92f), 30f);
            Panel(new Rect(card.x + 30f, card.y + 9f, card.width - 60f, 8f), o.Champion ? Sun : Coral, 4f);
            Pic(StageIcon(o.Stage), new Rect(card.x + 22f, card.y + 26f, 92f, 92f), Color.white);
            Words(new Rect(card.x + 130f, card.y + 20f, card.width - 160f, 40f),
                  $"{BoxingStrings.Stage(o.Stage).ToUpperInvariant()} · {SelectedFight % Campaign.FightsPerStage + 1}/{Campaign.FightsPerStage}", 28, Sky,
                  TextAnchor.MiddleLeft, 0f);
            bool open = _progress.Unlocked(Difficulty, SelectedFight);
            Letters(o.Name + (string.IsNullOrEmpty(o.Title) ? "" : " " + o.Title), new Vector2(card.x + 130f, card.y + 94f), 40f,
                    open ? Color.white : new Color(1f, 1f, 1f, 0.4f), BoxingLettering.Align.Left, gold: o.Champion && open);
            Stars(new Vector2(card.xMax - 150f, card.y + 26f), _progress.StarsOf(Difficulty, SelectedFight), 40f);
            // the rows
            var panel = new Rect(50f, 340f, 680f, 5 * RowHeight + 24f);
            Card(panel, Navy(0.92f), 30f);
            RowLine(panel, 0, Row.Mode, BoxingStrings.ModeRow, BoxingStrings.ModeClimb);
            RowLine(panel, 1, Row.Fight, BoxingStrings.FightRow, BoxingStrings.FightOf(SelectedFight + 1, Campaign.Fights));
            RowLine(panel, 2, Row.Difficulty, BoxingStrings.DifficultyRow, BoxingStrings.Difficulty(Difficulty));
            string outfit = BoxingLooks.Outfits[_progress.Outfit].name;
            int nextStars = _progress.OutfitsUnlocked < BoxingProgress.OutfitStars.Length ? BoxingProgress.OutfitStars[_progress.OutfitsUnlocked] : -1;
            RowLine(panel, 3, Row.Outfit, BoxingStrings.OutfitRow, outfit + (nextStars > 0 ? $"   ({_progress.TotalStars}/{nextStars} ★)" : ""));
            RowLine(panel, 4, Row.Gloves, BoxingStrings.GlovesRow, $"{_progress.Gloves + 1} / {BoxingProgress.GloveCount}");
            // the moves: little figures doing them
            float mx = 50f, my = panel.yMax + 18f;
            string[] figures = { "punch", "guard", "lean", "duck", "arms_up" };
            string[] captions = { BoxingStrings.MovePunch, BoxingStrings.MoveBlock, BoxingStrings.MoveDodge, BoxingStrings.MoveDuck, BoxingStrings.MoveSuper };
            for (int i = 0; i < figures.Length; i++)
            {
                var r = new Rect(mx + i * 136f, my, 128f, 150f);
                Card(r, Navy(0.82f), 22f);
                Pic(figures[i], new Rect(r.x + 14f, r.y + 6f, 100f, 100f), Color.white);
                Words(new Rect(r.x, r.y + 102f, r.width, 44f), captions[i], 22, Cream, TextAnchor.MiddleCenter, 0f);
            }
            // what starts it
            var prompt = PlayerGate.Waiting(_input, BoxingStrings.KeyboardHelp);
            if (_input != null && _input.Gestures != null) _input.Gestures.PlacementShownFrame = Time.frameCount;
            if (prompt.Title != null)
            {
                Words(new Rect(0f, 960f, w, 64f), prompt.Title, 46, prompt.Colour, TextAnchor.MiddleCenter, 4f);
                if (!string.IsNullOrEmpty(prompt.Subtitle)) Words(new Rect(0f, 1018f, w, 44f), prompt.Subtitle, 26, Color.white, TextAnchor.MiddleCenter, 2f);
            }
            Words(new Rect(58f, my + 156f, 900f, 34f), BoxingStrings.MenuHint, 22, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft, 2f);
        }

        /// <summary>A map row's height (five rows since the trainings' mode row, 2026-12-07).</summary>
        const float RowHeight = 54f;

        void RowLine(Rect panel, int i, Row row, string label, string value)
        {
            float ry = panel.y + 12f + i * RowHeight;
            bool selected = _row == row;
            if (selected) Panel(new Rect(panel.x + 10f, ry, panel.width - 20f, RowHeight - 4f), new Color(1f, 1f, 1f, 0.13f), 22f);
            Words(new Rect(panel.x + 26f, ry, 240f, RowHeight - 4f), label, 30, selected ? Sun : new Color(1f, 1f, 1f, 0.85f), TextAnchor.MiddleLeft, 0f);
            Words(new Rect(panel.x + 250f, ry, panel.width - 270f, RowHeight - 4f), (selected ? "‹  " : "") + value + (selected ? "  ›" : ""), 30,
                  Color.white, TextAnchor.MiddleLeft, 0f);
        }

        void Stars(Vector2 at, int n, float size)
        {
            for (int i = 0; i < 3; i++)
                Pic("star", new Rect(at.x + i * size * 1.05f, at.y, size, size), i < n ? Sun : new Color(1f, 1f, 1f, 0.22f));
        }

        /// <summary>The climb on the right: the four places from the gym at the bottom to the stars at the top, each its
        /// icon, its name, a dot a fight (won: gold, open: white, closed: dim), the champions a star, the chosen fight
        /// ringed, a belt for each champion beaten.</summary>
        void DrawClimb(float w)
        {
            float x0 = w - 640f, top = 60f, rowH = 196f;
            var panel = new Rect(x0, top - 14f, 600f, rowH * Campaign.Stages.Length + 20f);
            Card(panel, Navy(0.86f), 34f);
            for (int s = 0; s < Campaign.Stages.Length; s++)
            {
                int row = Campaign.Stages.Length - 1 - s;
                float y = top + row * rowH;
                bool belt = _progress.Belt(Difficulty, s);
                bool open = _progress.Unlocked(Difficulty, s * Campaign.FightsPerStage);
                Pic(StageIcon(s), new Rect(x0 + 22f, y + 20f, 110f, 110f), open ? Color.white : new Color(1f, 1f, 1f, 0.35f));
                Letters(BoxingStrings.Stage(s), new Vector2(x0 + 146f, y + 41f), 30f, open ? Color.white : new Color(1f, 1f, 1f, 0.45f),
                        BoxingLettering.Align.Left, gold: belt);
                if (belt) Pic("belt", new Rect(x0 + 146f, y + 104f, 104f, 65f), Color.white);
                for (int i = 0; i < Campaign.FightsPerStage; i++)
                {
                    int fight = s * Campaign.FightsPerStage + i;
                    bool champ = i == Campaign.FightsPerStage - 1;
                    float size = champ ? 66f : 50f;
                    var c = new Vector2(x0 + 400f + i * 76f, y + 128f - (champ ? 4f : 0f));
                    var r = new Rect(c.x - size / 2f, c.y - size / 2f, size, size);
                    bool won = _progress.Won(Difficulty, fight), unlocked = _progress.Unlocked(Difficulty, fight);
                    if (fight == SelectedFight)
                    {
                        float pulse = 7f + 3f * Mathf.Sin(Time.time * 5f);
                        Pic("disc", new Rect(r.x - pulse, r.y - pulse, r.width + pulse * 2f, r.height + pulse * 2f), Sky);
                    }
                    Pic("disc", r, won ? Sun : unlocked ? Color.white : new Color(1f, 1f, 1f, 0.18f));
                    var ink = won || unlocked ? Night : new Color(1f, 1f, 1f, 0.4f);
                    if (champ) Pic("star", new Rect(r.x + size * 0.2f, r.y + size * 0.18f, size * 0.6f, size * 0.6f), ink);
                    else Words(r, (fight + 1).ToString(), 26, ink, TextAnchor.MiddleCenter, 0f);
                }
                if (row < Campaign.Stages.Length - 1)
                    Pic("seg", new Rect(x0 + 74f, y + rowH - 14f, 6f, 30f), new Color(1f, 1f, 1f, open ? 0.5f : 0.15f));
            }
        }

        // ------------------------------------------------------------------ the results

        /// <summary>The results card on the screen's right half: the camera keeps the hero (cheering, or not) on the left
        /// (<see cref="WinnerShot"/>).</summary>
        void DrawResult(float w)
        {
            if (_bout == null) return;
            bool won = _bout.HeroWon;
            float cx = w * 0.75f;
            float pop = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(_phaseTime / 0.25f));
            var tint = won ? Sun : Coral;
            Pic("burst", new Rect(cx - 300f * pop, 22f, 600f * pop, 270f * pop), new Color(tint.r, tint.g, tint.b, 0.35f), Time.time * 8f);
            Letters(won ? BoxingStrings.YouWon : BoxingStrings.YouLost, new Vector2(cx, 123f), 100f * pop, won ? Color.white : Coral, gold: won,
                    age: _phaseTime, bounce: 0.025f);
            string how = _bout.Ending switch
            {
                Ending.KO => BoxingStrings.KO,
                Ending.TKO => BoxingStrings.TKO,
                _ => won ? BoxingStrings.WonOnPoints : BoxingStrings.LostOnPoints,
            };
            Letters(how, new Vector2(cx, 228f), 34f, Color.white, age: _phaseTime - 0.25f);
            // what it opened: two to a row under the stats (the card as tall as what it holds)
            var r = LastReward;
            var pills = new List<(string text, string icon)>();
            if (r != null && r.Won)
            {
                if (r.Champion) pills.Add((BoxingStrings.Champion, "belt"));
                else if (r.Belt) pills.Add((BoxingStrings.NewBelt, "belt"));
                if (r.NewGloves >= 0) pills.Add((BoxingStrings.NewGloves, "glove"));
                if (r.NewOutfits.Count > 0) pills.Add((BoxingStrings.NewOutfit, "star"));
            }
            float statsY = won ? 206f : 60f;
            float height = pills.Count > 0 ? statsY + 116f + 72f * ((pills.Count + 1) / 2) + 10f : statsY + 116f;
            var panel = new Rect(cx - 400f, 280f, 800f, height);
            Card(panel, Navy(0.93f), 40f);
            if (won)
            {
                string[] labels = { BoxingStrings.StarWin, BoxingStrings.StarNoDown, BoxingStrings.StarKO };
                bool[] got = { true, _bout.HeroKnockdowns == 0, _bout.Ending != Ending.Decision && _bout.Round < _bout.Level.Rounds };
                for (int i = 0; i < 3; i++)
                {
                    float x = panel.x + 134f + i * 266f;
                    float appear = Mathf.Clamp01((_phaseTime - 0.3f - i * 0.25f) / 0.2f);
                    float size = 110f * Mathf.Lerp(1.6f, 1f, appear);
                    if (appear > 0f) Pic("star", new Rect(x - size / 2f, panel.y + 78f - size / 2f, size, size), got[i] ? Sun : new Color(1f, 1f, 1f, 0.2f));
                    Words(new Rect(x - 135f, panel.y + 140f, 270f, 44f), labels[i], 26, got[i] ? Color.white : new Color(1f, 1f, 1f, 0.4f), TextAnchor.MiddleCenter, 0f);
                }
            }
            Words(new Rect(panel.x, panel.y + statsY, panel.width, 50f), BoxingStrings.Punches(_bout.Landed, _bout.Thrown), 32, Color.white, TextAnchor.MiddleCenter, 0f);
            for (int i = 0; i < pills.Count; i++)
            {
                int row = i / 2, inRow = Mathf.Min(2, pills.Count - row * 2);
                float px = cx + (i % 2 - (inRow - 1) * 0.5f) * 395f;
                var pr = new Rect(px - 185f, panel.y + statsY + 116f + row * 72f, 370f, 60f);
                Panel(pr, Sun, 30f);
                Pic(pills[i].icon, new Rect(pr.x + 8f, pr.y - 6f, 72f, 72f), Color.white);
                Words(new Rect(pr.x + 76f, pr.y, pr.width - 84f, pr.height), pills[i].text, 26, Night, TextAnchor.MiddleCenter, 0f);
            }
            if (_phaseTime > resultDelay)
            {
                float y = panel.yMax + 36f;
                Letters(won ? BoxingStrings.NextFight : BoxingStrings.TryAgain, new Vector2(cx, y + 35f), 32f, Color.white, gold: true,
                        wave: 0.03f);
                Words(new Rect(cx - 520f, y + 70f, 1040f, 50f), BoxingStrings.BackToMap, 30, Color.white, TextAnchor.MiddleCenter, 2f);
            }
        }
    }
}
