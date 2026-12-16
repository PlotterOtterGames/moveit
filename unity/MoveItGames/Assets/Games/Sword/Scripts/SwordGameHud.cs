using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// Shpata!'s screens on a 1080-high virtual screen, everything but a few IMGUI words in one draw (<see cref="HudBatch"/>):
    /// the pictures from tools/sword's sheet, the big words in our own lettering (<see cref="SwordLettering"/>), the
    /// fighters' faces from the portraits' texture (the batch's second texture).
    /// <para>The console polish (2026-11-25): a storybook knight's look instead of dark rounded panels (Wii Sports Resort's
    /// Swordplay shows almost nothing over the duel but the names and the rounds won; Switch Sports' Chambara clean badges;
    /// Skyward Sword parchment and gold):</para>
    /// <list type="bullet">
    /// <item><b>the duel</b>: each knight's face in a gold crest on its colour, its name on a ribbon, a flag a round won; the
    /// platform in the top middle as a little bridge of 24 planks on a walnut board over the water, both knights' faces on
    /// it (the crumbled ends' planks fall away in sudden death; a teetering end reddens), the clock in a gold medallion
    /// hanging under it, the round under that; the super's power as a sword whose blade fills with golden light, bottom
    /// left (two players: each their own, player 2's bottom right); the calls in the lettering, popping in letter by letter,
    /// crossed swords behind the round's; a red flash when cut, speed lines on a dodge;</item>
    /// <item><b>the intro</b>: the place's name in gold, then the two faces in their crests and "VS";</item>
    /// <item><b>the map</b>: the logo, the chosen duel on parchment, the rows on walnut, the moves on plaques, the climb on
    /// a scroll (each place's medallion, its duels as little shields);</item>
    /// <item><b>the results</b>: won or lost in the lettering, the stars on a sealed parchment, what it opened.</item>
    /// </list>
    /// </summary>
    public sealed partial class SwordGame
    {
        static readonly Color Night = SportHud.Night;
        static readonly Color Cream = new Color(1f, 0.95f, 0.86f);
        static readonly Color Ink = new Color(0.36f, 0.22f, 0.12f);
        static readonly Color Coral2 = new Color(1f, 0.45f, 0.4f);

        enum HudPass { All, Pictures, Words }
        HudPass _pass;
        HudBatch _hudBatch;
        Dictionary<string, Rect> _ui;
        Dictionary<string, float> _uiAspect;
        Vector2 _uvPx;
        SwordLettering _letters;
        readonly float[] _plankFell = new float[SwordWorld.Planks];

        bool MakeHudBatch()
        {
            if (_hudBatch != null) return true;
            if (art.sheet == null || art.sheetJson == null) return false;
            _uiAspect = new Dictionary<string, float>();
            _ui = SwordFx.Sheet(art.sheetJson, _uiAspect);
            _uvPx = new Vector2(1f / art.sheet.width, 1f / art.sheet.height);
            _letters = new SwordLettering(art.sheetJson);
            _hudBatch = new HudBatch(art.sheet, _portraits != null ? (Texture)_portraits.Atlas : art.sheet);
            return true;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;   // nothing here takes input: only the repaint draws
            if (PerfSwitches.Get("hud") == "off") return;            // measuring on the box: the HUD's cost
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
            switch (Current)
            {
                case Phase.Waiting: DrawMap(w); break;
                case Phase.Intro: DrawIntro(w); break;
                case Phase.Duel: DrawDuel(w); break;
                case Phase.Result: DrawResult(w); break;
                case Phase.Showdown: DrawShowdown(w); break;
                case Phase.Slice: SliceHud(w); break;
            }
        }

        // ------------------------------------------------------------------ pieces

        float Aspect(string name) => _uiAspect != null && _uiAspect.TryGetValue(name, out var a) ? a : 1f;

        void Pic(string name, Rect r, Color tint, float degrees = 0f)
        {
            if (!_ui.TryGetValue(name, out var uv)) return;
            SheetQuad(r, uv, tint, degrees);
        }

        /// <summary>A quad from the sheet: into the batch (the pictures' pass), or IMGUI's (no batch); turned
        /// <paramref name="degrees"/> about its centre, or about <paramref name="pivot"/>.</summary>
        void SheetQuad(Rect r, Rect uv, Color tint, float degrees, Vector2? pivot = null)
        {
            if (_pass == HudPass.Pictures)
            {
                if (pivot.HasValue) _hudBatch.Image(r, uv, tint, degrees, pivot.Value);
                else _hudBatch.Image(r, uv, tint, degrees);
            }
            else if (_pass == HudPass.All)
            {
                var old = GUI.color;
                var m = GUI.matrix;
                var c = (Vector3)(pivot ?? r.center);
                if (degrees != 0f) GUI.matrix = m * Matrix4x4.TRS(c, Quaternion.Euler(0f, 0f, degrees), Vector3.one) * Matrix4x4.TRS(-c, Quaternion.identity, Vector3.one);
                GUI.color = HudBatch.Tint(tint);
                // a negative width or height mirrors it, like the batch
                var dr = r;
                var duv = uv;
                if (dr.width < 0f) { dr.x += dr.width; dr.width = -dr.width; duv.x += duv.width; duv.width = -duv.width; }
                if (dr.height < 0f) { dr.y += dr.height; dr.height = -dr.height; duv.y += duv.height; duv.height = -duv.height; }
                GUI.DrawTextureWithTexCoords(dr, art.sheet, duv);
                GUI.color = old;
                GUI.matrix = m;
            }
        }

        /// <summary>The left <paramref name="k"/> of a picture (the gauge's light); <paramref name="mirror"/>: the right
        /// end of it, mirrored (player 2's gauge points left).</summary>
        void PicPart(string name, Rect r, float k, Color tint, bool mirror = false)
        {
            if (k <= 0.001f || !_ui.TryGetValue(name, out var uv)) return;
            k = Mathf.Clamp01(k);
            var part = new Rect(uv.x, uv.y, uv.width * k, uv.height);
            var rect = mirror ? new Rect(r.xMax, r.y, -r.width * k, r.height) : new Rect(r.x, r.y, r.width * k, r.height);
            SheetQuad(rect, part, tint, 0f);
        }

        /// <summary>A picture of the sheet stretched over <paramref name="r"/> in nine pieces: corners
        /// <paramref name="border"/> px on the screen, <paramref name="srcBorder"/> px of the sheet's picture.</summary>
        void Nine(string name, Rect r, float border, float srcBorder, Color tint)
        {
            if (!_ui.TryGetValue(name, out var uv)) return;
            var ub = new Vector2(srcBorder * _uvPx.x, srcBorder * _uvPx.y);
            if (_pass == HudPass.Pictures) _hudBatch.Nine(r, Mathf.Min(border, Mathf.Min(r.width, r.height) * 0.5f), uv, ub, tint, true, true);
            else if (_pass == HudPass.All)
            {
                float b = Mathf.Min(border, Mathf.Min(r.width, r.height) * 0.5f);
                float[] xs = { r.x, r.x + b, r.xMax - b, r.xMax }, ys = { r.y, r.y + b, r.yMax - b, r.yMax };
                float[] us = { uv.xMin, uv.xMin + ub.x, uv.xMax - ub.x, uv.xMax }, vs = { uv.yMax, uv.yMax - ub.y, uv.yMin + ub.y, uv.yMin };
                for (int i = 0; i < 3; i++)
                    for (int j = 0; j < 3; j++)
                    {
                        var dr = Rect.MinMaxRect(xs[i], ys[j], xs[i + 1], ys[j + 1]);
                        var du = Rect.MinMaxRect(us[i], vs[j + 1], us[i + 1], vs[j]);
                        if (dr.width > 0f && dr.height > 0f) SheetQuad(dr, du, tint, 0f);
                    }
            }
        }

        /// <summary>Kept for the shapes Superboks!'s sheet has (the panel): rounded, tinted.</summary>
        void Panel(Rect r, Color tint, float corner = 24f) => Nine("panel", r, corner, 40f, tint);

        void Words(Rect r, string text, int size, Color colour, TextAnchor anchor, float outline, bool imgui = false, float grow = 1f)
        {
            imgui |= text.IndexOf('★') >= 0;
            if (_pass == HudPass.Pictures) { if (!imgui) SportHud.Text(_hudBatch, r, text, size, colour, anchor, outline, grow: grow); }
            else if (_pass == HudPass.All || imgui) SportHud.Text(r, text, Mathf.RoundToInt(size * grow), colour, anchor, outline);
        }

        /// <summary>Words in our lettering, their capitals' middle at <paramref name="at"/>.y (see
        /// <see cref="SwordLettering.Draw"/>).</summary>
        void Letters(string text, Vector2 at, float cap, Color tint, SwordLettering.Align align = SwordLettering.Align.Center, bool gold = false,
                     float age = -1f, float bounce = 0f, float wave = 0f)
        {
            if (_letters == null || !_letters.Ready || _pass == HudPass.Words) return;
            _letters.Draw(text, at, cap, tint, align, gold, (r, uv, c, d) => SheetQuad(r, uv, c, d), age, bounce, wave, Time.unscaledTime);
        }

        float LettersWidth(string text, float cap) => _letters != null ? _letters.Width(text, cap) : 0f;

        /// <summary>A fighter's face (the portraits' texture): into the batch, or IMGUI's.</summary>
        void Portrait(int index, Rect r, Color tint)
        {
            if (_portraits == null || !_portraits.Has(index)) return;
            var uv = SwordPortraits.Uv(index);
            if (_pass == HudPass.Pictures) _hudBatch.Picture(r, uv, tint, true, 0f, r.center);
            else if (_pass == HudPass.All)
            {
                var old = GUI.color;
                GUI.color = HudBatch.Tint(tint);
                GUI.DrawTextureWithTexCoords(r, _portraits.Atlas, uv);
                GUI.color = old;
            }
        }

        /// <summary>A knight's face in its crest: a disc in its colour, the face, the gold ring (radius = the ring's).</summary>
        void Crest(Vector2 c, float radius, int index, Color colour, float alpha = 1f)
        {
            var r = new Rect(c.x - radius, c.y - radius, radius * 2f, radius * 2f);
            Pic("crest_back", r, new Color(colour.r, colour.g, colour.b, alpha));
            float f = radius * 0.8f;
            Portrait(index, new Rect(c.x - f, c.y - f * 1.02f, f * 2f, f * 2f), new Color(1f, 1f, 1f, alpha));
            Pic("crest", r, new Color(1f, 1f, 1f, alpha));
        }

        /// <summary>A place's medallion: its icon in the crest's gold ring.</summary>
        void PlaceCrest(int place, Vector2 c, float radius, Color tint)
        {
            float f = radius * 0.86f;
            Pic(StageIcon(place), new Rect(c.x - f, c.y - f, f * 2f, f * 2f), tint);
            Pic("crest", new Rect(c.x - radius, c.y - radius, radius * 2f, radius * 2f), tint);
        }

        /// <summary>A banner ribbon whose band covers <paramref name="r"/> (the ends fold behind beyond it), tinted.</summary>
        void Ribbon(Rect r, Color colour)
        {
            // the pieces' cells (tools/sword/hud_art.py): ends 160 x 104 (the band's fold 47.8 px in from the outside end),
            // the middle 64 x 104
            float k = r.height / 104f;
            float endW = 160f * k;
            var left = new Rect(r.x - 47.8f * k, r.y, endW, r.height);
            var right = new Rect(r.xMax - 112.2f * k, r.y, endW, r.height);
            Pic("ribbon_l", left, colour);
            Pic("ribbon_r", right, colour);
            float m0 = left.xMax - 1f, m1 = right.x + 1f;
            if (m1 > m0) Pic("ribbon_m", new Rect(m0, r.y, m1 - m0, r.height), colour);
        }

        string NameOf(int fighter)
        {
            if (_mode == 1) return SwordStrings.Player(fighter + 1);
            if (fighter == 0) return _mode == 2 ? SwordStrings.Us : SwordStrings.Hero;
            return SwordCampaign.Opponent(SelectedDuel).Name.ToUpperInvariant();
        }

        Color ColourOf(int fighter)
        {
            if (fighter == 0) return _mode == 1 ? Coral : Sky;
            if (_mode == 1) return Sky;
            // the opponent's colour, kept (its look is a whole ChibiLook, 24 colours parsed: ~3.5 % of the box's main
            // thread when it was made again every frame)
            string id = SwordCampaign.Opponent(SelectedDuel).Id;
            if (id != _colourOf)
            {
                _colourOf = id;
                _foeColour = SwordLooks.Opponent(id).Colour;
            }
            return _foeColour;
        }

        string _colourOf;
        Color _foeColour;

        // ------------------------------------------------------------------ the duel

        void DrawDuel(float w)
        {
            if (_duel == null) return;
            if (_hurtFlash > 0.01f) Pic("panel", new Rect(-60f, -60f, w + 120f, GameHud.Height + 120f), new Color(0.9f, 0.1f, 0.15f, _hurtFlash * 0.26f));
            if (_dodgeFlash > 0.01f) DodgeLines(w);
            for (int i = 0; i < 2; i++)
                if (_duel.Fighters[i].Human && _duel.Fighters[i].Act == Act.Super) SuperLines(w, _duel.Fighters[i].ActTime);
            if (_superFlash > 0.01f) Pic("panel", new Rect(-60f, -60f, w + 120f, GameHud.Height + 120f), new Color(1f, 0.95f, 0.75f, _superFlash * 0.55f));
            if (_split) Pic("seg", new Rect(w / 2f - 4f, 0f, 8f, GameHud.Height), new Color(0.12f, 0.08f, 0.06f, 0.95f));
            DrawPlates(w);
            DrawPlatformBar(w);
            DrawPower(0, false, w);
            if (_mode == 1) DrawPower(1, true, w);
            DrawPopups();
            DrawCalls(w);
            if (_tip != null && Time.time < _tipUntil)
            {
                float tw = Mathf.Min(w - 160f, 24f * _tip.Length * 0.6f + 110f);
                var r = new Rect(w / 2f - tw / 2f, 978f, tw, 72f);
                Nine("parchment", r, 30f, 64f, Color.white);
                Words(r, _tip, 28, Ink, TextAnchor.MiddleCenter, 0f);
            }
            if (_pass == HudPass.Pictures) return;
            if (_paused) PlayerGate.DrawPaused(w, _input);
            else if (!UsingKeys && _mode == 0) PlayerGate.DrawEdgeWarning(w, _input, 880f);
        }

        /// <summary>The two knights' plates: the crest with the face, the name on a ribbon, a flag a round won.</summary>
        void DrawPlates(float w)
        {
            string title = _mode != 1 ? SwordCampaign.Opponent(SelectedDuel).Title : null;
            Plate(false, NameOf(0), null, _duel.Hero.Wins, ColourOf(0), 0, w);
            Plate(true, NameOf(1), string.IsNullOrEmpty(title) ? null : title, _duel.Foe.Wins, ColourOf(1), 1, w);
        }

        readonly float[] _flagAt = { -1f, -1f, -1f, -1f };

        void Plate(bool right, string name, string title, int wins, Color colour, int index, float w)
        {
            const float r = 90f, cy = 112f;
            float cx = right ? w - 112f : 112f;
            const float rh = 88f, most = 330f;
            // a long name ("KALORËSI I DRAGOIT") smaller, its ribbon no longer than the gap to the bridge bar
            float cap = Mathf.Min(34f, most / Mathf.Max(1f, LettersWidth(name, 1f)));
            float rw = Mathf.Max(150f, LettersWidth(name, cap) + 84f);
            float ry = cy - 62f;
            float rx = right ? cx - r + 12f - rw : cx + r - 12f;
            Ribbon(new Rect(rx, ry, rw, rh), colour);
            Letters(name, new Vector2(rx + rw / 2f, ry + rh / 2f), cap, Color.white);
            // the rounds: a flag a round won (unfurling as it's won), an empty one still to win
            for (int i = 0; i < _duel.Level.RoundsToWin; i++)
            {
                const float fw = 100f, fh = 90f;
                float fx = right ? rx + rw - 34f - fw - i * 88f : rx + 34f + i * 88f;
                var fr = new Rect(fx, ry + rh - 8f, fw, fh);
                Pic("flag_pole", fr, Color.white);
                int slot = index * 2 + i;
                if (i < wins)
                {
                    if (_flagAt[slot] < 0f) _flagAt[slot] = Time.unscaledTime;
                    float u = Mathf.Clamp01((Time.unscaledTime - _flagAt[slot]) / 0.35f);
                    float s = u < 1f ? Mathf.Lerp(0.2f, 1f, 1f - (1f - u) * (1f - u)) : 1f + 0.03f * Mathf.Sin(Time.unscaledTime * 3f + i);
                    // the cloth grows from the pole (its left edge stays where the pole is)
                    float poleX = fr.x + fr.width * 24f / 160f;
                    var cr = new Rect(poleX + (fr.x - poleX) * s, fr.y + (fr.height * 52f / 144f) * (1f - s), fr.width * s, fr.height * s);
                    Pic("flag_cloth", cr, colour);
                }
                else
                {
                    _flagAt[slot] = -1f;
                    Pic("flag_empty", fr, new Color(1f, 1f, 1f, 0.5f));
                }
            }
            if (title != null)
                Letters(title, new Vector2(rx + rw / 2f, ry + rh + 104f), 22f, Sun);
            Crest(new Vector2(cx, cy), r, index, colour);
        }

        int _clockSecs = -1;
        string _clockText = "";

        /// <summary>The platform as a little bridge in the top middle: a walnut board, the water across it, the platform's
        /// 24 planks (those past the crumbled ends fall away), both knights' faces on it (their crests: one in the water bobs
        /// under it); an end where a knight teeters reddens. The clock in a gold medallion under the board, the round under
        /// it.</summary>
        void DrawPlatformBar(float w)
        {
            const float bw = 700f, bh = 96f;
            float half = _duel.Level.Half;
            float bx = w / 2f - bw / 2f, by = 14f;
            Nine("board", new Rect(bx, by, bw, bh), 36f, 48f, Color.white);
            float wx0 = bx + 34f, wx1 = bx + bw - 34f, wy = by + 28f, wh = 40f;
            Nine("water", new Rect(wx0, wy, wx1 - wx0, wh), 14f, 20f, Color.white);
            float px0 = wx0 + 22f, px1 = wx1 - 22f;
            float pw = (px1 - px0) / SwordWorld.Planks;
            for (int i = 0; i < SwordWorld.Planks; i++)
            {
                float z = -SwordWorld.Half + (i + 0.5f) * 2f * SwordWorld.Half / SwordWorld.Planks;
                bool gone = z < _duel.EdgeHero - 0.02f || z > _duel.EdgeFoe + 0.02f;
                if (!gone) { _plankFell[i] = -1f; }
                else if (_plankFell[i] < 0f) _plankFell[i] = Time.unscaledTime;
                float drop = 0f, alpha = 1f;
                if (gone)
                {
                    float t = Time.unscaledTime - _plankFell[i];
                    if (t > 0.7f) continue;
                    drop = t < 0.2f ? 2f * Mathf.Sin(t * 70f) : 260f * (t - 0.2f) * (t - 0.2f);
                    alpha = 1f - Mathf.Clamp01((t - 0.35f) / 0.35f);
                }
                Pic("plank", new Rect(px0 + i * pw - 1f, wy - 6f + drop, pw + 2f, wh + 12f), new Color(1f, 1f, 1f, alpha));
            }
            float X(float zz) => px0 + (zz + SwordWorld.Half) / (2f * SwordWorld.Half) * (px1 - px0);
            for (int i = 0; i < 2; i++)
            {
                float room = _duel.RoomBehind(i);
                if (room < Duel.TeeterZone && _duel.Phase == DuelPhase.Fighting)
                {
                    float pulse = 0.45f + 0.35f * Mathf.Sin(Time.unscaledTime * 12f);
                    float ex = i == 0 ? X(_duel.EdgeHero) - 26f : X(_duel.EdgeFoe) - 26f;
                    Pic("disc", new Rect(ex, wy - 8f, 52f, 56f), new Color(Coral.r, Coral.g, Coral.b, pulse));
                }
            }
            for (int i = 0; i < 2; i++)
            {
                float z = _duel.Phase == DuelPhase.Rest ? (i == 0 ? -0.5f : 0.5f) * _duel.Level.Gap : _duel.PositionOf(i);
                bool inWater = _duel.Faller == i && _duel.Phase is DuelPhase.Falling or DuelPhase.Over;
                float mx = X(Mathf.Clamp(z, -half - 0.4f, half + 0.4f));
                float bob = inWater ? 22f + 4f * Mathf.Sin(Time.unscaledTime * 4f) : 0f;
                Crest(new Vector2(mx, wy + wh / 2f - 12f + bob), 32f, i, ColourOf(i));
            }
            // the clock
            int secs = Mathf.CeilToInt(_duel.RoundClock);
            if (secs != _clockSecs)
            {
                _clockSecs = secs;
                _clockText = $"{secs / 60}:{secs % 60:00}";
            }
            const float mr = 64f;
            var mc = new Vector2(w / 2f, by + bh + 32f);
            Pic("medallion", new Rect(mc.x - mr, mc.y - mr, mr * 2f, mr * 2f), Color.white);
            if (_duel.Sudden)
            {
                bool blink = Mathf.Repeat(Time.unscaledTime, 0.6f) < 0.3f;
                Letters("!", mc, 54f, blink ? Coral : Sun);
            }
            else
            {
                bool hurry = secs <= 10 && _duel.Phase == DuelPhase.Fighting;
                float beat = hurry ? 1f + 0.12f * Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f)) : 1f;
                Letters(_clockText, mc, 38f * beat, hurry ? Coral2 : Color.white);
            }
            Letters(SwordStrings.Round(_duel.Round), new Vector2(mc.x, mc.y + mr + 18f), 26f, Sun);
        }

        /// <summary>A player's super power, bottom left (player 2: bottom right, mirrored): a sword lying along the bottom,
        /// its blade filling with golden light; full, it glows and twinkles and the little figure shows how (both arms
        /// up).</summary>
        void DrawPower(int fighter, bool right, float w)
        {
            var f = _duel.Fighters[fighter];
            if (!f.Human) return;
            bool full = f.Power >= 1f;
            float pulse = full ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f) : 0f;
            const float hiltW = 108f, hiltH = 95f, bladeW = 480f, bladeH = 84f, y = 970f;
            float total = hiltW - 22f + bladeW;
            float x0 = right ? w - 40f - total : 40f;
            // the hilt at the outside end, the blade toward the middle
            var hilt = right ? new Rect(x0 + total, y, -hiltW, hiltH) : new Rect(x0, y, hiltW, hiltH);
            var blade = right ? new Rect(x0, y + (hiltH - bladeH) / 2f, bladeW, bladeH) : new Rect(x0 + hiltW - 22f, y + (hiltH - bladeH) / 2f, bladeW, bladeH);
            var bladeDrawn = right ? new Rect(blade.xMax, blade.y, -blade.width, blade.height) : blade;
            if (full) Pic("disc", new Rect(blade.x - 30f, blade.y - 20f, blade.width + 60f, blade.height + 40f), new Color(1f, 0.8f, 0.3f, 0.18f + 0.18f * pulse));
            Pic("gauge_blade", bladeDrawn, Color.white);
            float k = Mathf.Clamp01(f.Power);
            PicPart("gauge_fill", blade, k, full ? Color.Lerp(Color.white, new Color(1f, 1f, 0.85f), pulse) : new Color(1f, 1f, 1f, 0.92f), right);
            Pic("gauge_hilt", hilt, Color.white);
            if (full)
            {
                float tipX = right ? blade.x + 18f : blade.xMax - 18f;
                float ts = 70f + 26f * pulse;
                Pic("twinkle", new Rect(tipX - ts / 2f, blade.center.y - ts / 2f, ts, ts), Color.white, Time.unscaledTime * 90f);
            }
            float labelX = right ? x0 + total - 30f : x0 + 30f;
            Letters("SUPER", new Vector2(labelX, y - 18f), 26f, full ? Sun : Color.white,
                    right ? SwordLettering.Align.Right : SwordLettering.Align.Left);
            if (full && f.Act is Act.Ready or Act.Recover)
            {
                float fx = right ? x0 - 140f : x0 + total + 20f;
                Pic("arms_up", new Rect(fx, 918f - pulse * 10f, 120f, 120f), Sun);
                if (!right && _mode != 1) Words(new Rect(x0 + total + 150f, 948f, 600f, 70f), SwordStrings.PowerFull, 32, Sun, TextAnchor.MiddleLeft, 3f);
            }
        }

        /// <summary>The super: focus lines rushing in from the screen's edges toward its middle (manga's speed lines), gold
        /// as the hero rises, white as it dives.</summary>
        void SuperLines(float w, float t)
        {
            if (!_ui.TryGetValue("streak", out var uv)) return;
            var centre = new Vector2(w / 2f, GameHud.Height * 0.48f);
            float dive = Mathf.Clamp01((t - Duel.SuperRise) / Duel.SuperDive);
            var tint = Color.Lerp(new Color(1f, 0.85f, 0.35f), Color.white, dive);
            const int n = 30;
            for (int i = 0; i < n; i++)
            {
                float seed = Mathf.Sin(i * 12.9898f) * 43758.5453f;
                float jitter = seed - Mathf.Floor(seed);
                float flicker = Mathf.Repeat(Time.unscaledTime * (5f + jitter * 4f) + jitter, 1f);
                float angle = i * 360f / n + jitter * 9f;
                float len = 380f + 360f * jitter + 120f * flicker;
                float inner = 470f + 260f * (1f - flicker) - 140f * dive;
                // a streak lying from `inner` px out toward the edge along `angle`, its bright end outside
                var r = new Rect(centre.x + inner, centre.y - 9f - 6f * jitter, len, 18f + 12f * jitter);
                tint.a = 0.35f + 0.4f * (1f - flicker);
                SheetQuad(r, uv, tint, angle, centre);
            }
        }

        void DodgeLines(float w)
        {
            float a = _dodgeFlash;
            for (int i = 0; i < 7; i++)
            {
                float y = 180f + i * 120f + (i % 2) * 40f;
                float len = 380f + (i % 3) * 120f;
                float slide = (1f - a) * 160f;
                Pic("streak", new Rect(-60f + slide, y, len, 30f), new Color(0.85f, 1f, 0.9f, a * 0.65f));
                Pic("streak", new Rect(w + 60f - slide, y + 60f, -len, 30f), new Color(0.85f, 1f, 0.9f, a * 0.65f));
            }
        }

        void DrawPopups()
        {
            foreach (var p in _popups)
            {
                var screen = (p.Cam != null ? p.Cam : cam).WorldToScreenPoint(p.World);
                if (screen.z <= 0f) continue;
                var g = GameHud.FromScreen(screen);
                var c = p.Color;
                c.a = Mathf.Clamp01(1.3f - p.Age);
                g.y = Mathf.Clamp(g.y, 260f, 880f);
                Letters(p.Text, g, 46f, c, age: p.Age, bounce: 0.02f);
            }
        }

        void DrawCalls(float w)
        {
            int newest = -1;
            for (int i = 0; i < _calls.Count; i++)
                if (Time.time >= _calls[i].at && (newest < 0 || _calls[i].at >= _calls[newest].at)) newest = i;
            if (newest < 0) return;
            var c = _calls[newest];
            float age = Time.time - c.at;
            float fade = Mathf.Clamp01((c.life - age) / 0.25f);
            // before the horn, in the middle; in the duel, low over the see-through hero (the opponent's tells stay clear)
            float y = _duel != null && _duel.Phase == DuelPhase.Starting || Current == Phase.Intro ? 470f : 800f;
            float cap = c.size * 0.82f;
            if (c.swords)
            {
                float s = age < 0.14f ? Mathf.Lerp(0.3f, 1.12f, age / 0.14f) : age < 0.26f ? Mathf.Lerp(1.12f, 1f, (age - 0.14f) / 0.12f) : 1f;
                float sw = cap * 3.6f * s;
                Pic("crossed_swords", new Rect(w / 2f - sw / 2f, y - sw / 2f, sw, sw), new Color(1f, 1f, 1f, fade), (1f - Mathf.Clamp01(age / 0.26f)) * -25f);
            }
            else if (c.size >= 120)
            {
                float pop = age < 0.12f ? Mathf.Lerp(0.5f, 1.12f, age / 0.12f) : age < 0.22f ? Mathf.Lerp(1.12f, 1f, (age - 0.12f) / 0.1f) : 1f;
                Pic("burst", new Rect(w / 2f - 300f * pop, y - 190f * pop, 600f * pop, 380f * pop), new Color(c.colour.r, c.colour.g, c.colour.b, 0.42f * fade), age * 20f);
            }
            var col = c.gold ? Color.white : c.tint;
            col.a = fade;
            Letters(c.text, new Vector2(w / 2f, y), cap, col, SwordLettering.Align.Center, c.gold, age, 0.018f);
            if (!string.IsNullOrEmpty(c.sub))
            {
                var sub = c.colour;
                sub.a = fade;
                Words(new Rect(0f, y + cap * 0.62f + 6f, w, 60f), c.sub, 40, sub, TextAnchor.MiddleCenter, 4f);
            }
        }

        // ------------------------------------------------------------------ the intro

        static string StageIcon(int stage) => stage switch { 0 => "stage_lake", 1 => "stage_ship", 2 => "stage_castle", _ => "stage_clouds" };

        void DrawIntro(float w)
        {
            int place = PlaceNow;
            float t = _phaseTime;
            if (t < 1.5f)
            {
                float a = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((1.5f - t) / 0.25f);
                var c = new Color(1f, 1f, 1f, a);
                PlaceCrest(place, new Vector2(w / 2f, 150f), 78f, c);
                Letters(SwordStrings.Stage(place), new Vector2(w / 2f, 300f), 92f, c, SwordLettering.Align.Center, true, t - 0.1f, 0.02f);
                Words(new Rect(0f, 360f, w, 60f), SwordStrings.StageLine(place), 40, c, TextAnchor.MiddleCenter, 3f);
                return;
            }
            if (t > 3.2f) return;
            float u = Mathf.Clamp01((t - 1.5f) / 0.25f) * Mathf.Clamp01((3.2f - t) / 0.25f);
            float slide = 1f - Mathf.Clamp01((t - 1.5f) / 0.3f);
            slide = slide * slide * 420f;
            var white = new Color(1f, 1f, 1f, u);
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? 270f - slide : w - 270f + slide;
                var col = ColourOf(i);
                Crest(new Vector2(x, 740f), 118f, i, col, u);
                string name = NameOf(i);
                float cap = 38f, rw = Mathf.Max(200f, LettersWidth(name, cap) + 84f);
                Ribbon(new Rect(x - rw / 2f, 866f, rw, 84f), new Color(col.r, col.g, col.b, u));
                Letters(name, new Vector2(x, 908f), cap, white);
                if (i == 1 && _mode != 1)
                {
                    var o = SwordCampaign.Opponent(SelectedDuel);
                    if (!string.IsNullOrEmpty(o.Title)) Letters(o.Title, new Vector2(x, 982f), 26f, new Color(Sun.r, Sun.g, Sun.b, u));
                }
            }
            // "VS" low between the two crests, over crossed swords (at the crests' height it sat on the opponent's chest)
            float vs = 1f + 0.05f * Mathf.Sin(t * 6f);
            Pic("crossed_swords", new Rect(w / 2f - 160f, 760f, 320f, 320f), white, Mathf.Sin(t * 2f) * 3f);
            Letters("VS", new Vector2(w / 2f, 920f), 120f * vs, white, SwordLettering.Align.Center, true, t - 1.55f);
            if (_mode != 1)
            {
                var o = SwordCampaign.Opponent(SelectedDuel);
                Letters($"{SwordStrings.Stage(place)} · {SwordStrings.DuelOf(SelectedDuel + 1, SwordCampaign.Fights)}", new Vector2(w / 2f, 62f), 30f,
                        new Color(Cream.r, Cream.g, Cream.b, u));
                if (o.Champion) Letters(SwordStrings.ChampionDuel, new Vector2(w / 2f, 124f), 44f, white, SwordLettering.Align.Center, true, t - 1.6f);
            }
            else Letters(SwordStrings.Stage(place), new Vector2(w / 2f, 62f), 34f, new Color(Cream.r, Cream.g, Cream.b, u));
        }

        // ------------------------------------------------------------------ the map

        void DrawMap(float w)
        {
            bool versus = Mode == 1;
            var o = SwordCampaign.Opponent(SelectedDuel);
            // the logo (its picture: "SHPATA!" in gold, a sword through it), the line under it
            float lh = 176f, lw = lh * Aspect("logo");
            Pic("logo", new Rect(26f, 6f, lw, lh), Color.white);
            Words(new Rect(52f, 176f, 900f, 44f), ShowdownStrings.GameLine(_progress.Game) ?? (versus ? SwordStrings.VersusLine : Mode == 2 ? SwordStrings.TogetherLine : SwordStrings.Climb), 30, Color.white,
                  TextAnchor.MiddleLeft, 3f);
            // the scroll on the right: the climb, Showdown's path, or Speed Slice's
            if (_progress.Game == 2) DrawShowdownPath(w);
            else if (_progress.Game == 1) SliceMapScroll(w);
            else DrawClimb(w);
            // the chosen duel on parchment (two against each other: the place); the solo games' own cards
            var card = new Rect(40f, 226f, 640f, 190f);
            Nine("parchment", card, 40f, 64f, Color.white);
            if (_progress.Game == 2) DrawShowdownCard(card);
            else if (_progress.Game == 1) SliceMapCard(card);
            else
            {
                int place = PlaceNow;
                PlaceCrest(versus ? place : o.Stage, new Vector2(card.x + 92f, card.y + 86f), 58f, Color.white);
                if (versus)
                {
                    Words(new Rect(card.x + 170f, card.y + 22f, card.width - 190f, 36f), SwordStrings.Players(1), 26, Ink, TextAnchor.MiddleLeft, 0f);
                    Letters(SwordStrings.Stage(place), new Vector2(card.x + 172f, card.y + 86f), 46f, Color.white, SwordLettering.Align.Left);
                    Words(new Rect(card.x + 40f, card.y + 136f, card.width - 70f, 46f), SwordStrings.StageLine(place), 26, Ink, TextAnchor.MiddleLeft, 0f);
                }
                else
                {
                    Words(new Rect(card.x + 170f, card.y + 22f, card.width - 190f, 36f),
                          $"{SwordStrings.Stage(o.Stage).ToUpperInvariant()} · {SelectedDuel % SwordCampaign.FightsPerStage + 1}/{SwordCampaign.FightsPerStage}", 26, Ink,
                          TextAnchor.MiddleLeft, 0f);
                    string name = o.Name + (string.IsNullOrEmpty(o.Title) ? "" : " " + o.Title);
                    float cap = Mathf.Min(44f, 430f / Mathf.Max(1f, LettersWidth(name, 1f)));
                    Letters(name, new Vector2(card.x + 172f, card.y + 86f), cap, Color.white, SwordLettering.Align.Left, o.Champion);
                    string line = !_progress.Unlocked(Difficulty, SelectedDuel) ? SwordStrings.Locked : SwordStrings.Tip(o.Id);
                    Words(new Rect(card.x + 40f, card.y + 136f, card.width - 70f, 46f), line, 26, Ink, TextAnchor.MiddleLeft, 0f);
                    Stars(new Vector2(card.xMax - 160f, card.y + 18f), _progress.StarsOf(Difficulty, SelectedDuel), 42f);
                }
            }
            // the rows on walnut
            var rows = Rows();
            var panel = new Rect(40f, card.yMax + 12f, 640f, rows.Count * RowH + 26f + 36f);
            Nine("board", panel, 40f, 48f, Color.white);
            for (int i = 0; i < rows.Count; i++)
            {
                switch (rows[i])
                {
                    case Row.Game: RowLine(panel, i, Row.Game, ShowdownStrings.GameRow, ShowdownStrings.GameName(_progress.Game)); break;
                    case Row.Players: RowLine(panel, i, Row.Players, SwordStrings.PlayersRow, SwordStrings.Players(Mode)); break;
                    case Row.Duel when _progress.Game == 1: SliceRowLine(panel, i); break;
                    case Row.Duel when _progress.Game == 2:
                        RowLine(panel, i, Row.Duel, ShowdownStrings.StageRow, ShowdownStrings.StageOf(ShowdownStageNow + 1, ShowdownProgress.Stages));
                        break;
                    case Row.Duel:
                        RowLine(panel, i, Row.Duel, versus ? SwordStrings.PlaceRow : SwordStrings.DuelRow,
                                versus ? SwordStrings.Stage(PlaceNow) : SwordStrings.DuelOf(SelectedDuel + 1, SwordCampaign.Fights));
                        break;
                    case Row.Difficulty: RowLine(panel, i, Row.Difficulty, SwordStrings.DifficultyRow, SwordStrings.Difficulty(Difficulty)); break;
                    case Row.Outfit:
                    {
                        int next = _progress.OutfitsUnlocked < SwordProgress.OutfitStars.Length ? SwordProgress.OutfitStars[_progress.OutfitsUnlocked] : -1;
                        RowLine(panel, i, Row.Outfit, SwordStrings.OutfitRow,
                                SwordLooks.Outfits[_progress.Outfit].name + (next > 0 ? $"   ({_progress.TotalStars}/{next} ★)" : ""));
                        break;
                    }
                    default: RowLine(panel, i, Row.Sword, SwordStrings.SwordRow, $"{_progress.Sword + 1} / {SwordProgress.SwordCount}"); break;
                }
            }
            Words(new Rect(panel.x + 30f, panel.yMax - 46f, panel.width - 50f, 34f), SwordStrings.MenuHint, 19, new Color(1f, 0.93f, 0.8f, 0.75f),
                  TextAnchor.MiddleLeft, 0f);
            // the moves: little figures doing them on plaques (two rows of four)
            float mx = 40f, my = panel.yMax + 8f;
            string[] figures = { "swing", "chop", "shield_up", "shield_front", "lean", "jump", "two_hands", "arms_up" };
            string[] captions =
            {
                SwordStrings.MoveSwing, SwordStrings.MoveChop, SwordStrings.MoveShieldUp, SwordStrings.MoveShieldFront, SwordStrings.MoveLean,
                SwordStrings.MoveJump, SwordStrings.MoveCleave, SwordStrings.MoveSuper,
            };
            if (_progress.Game == 1) { figures = new[] { "swing", "chop" }; captions = new[] { SliceStrings.MoveAcross, SliceStrings.MoveDown }; }
            for (int i = 0; i < figures.Length; i++)
            {
                var r = new Rect(mx + (i % 4) * 161f, my + (i / 4) * 106f, 152f, 100f);
                if (r.yMax > 1010f) break;
                Nine("plaque", r, 30f, 48f, Color.white);
                Pic(figures[i], new Rect(r.x + 40f, r.y + 2f, 72f, 72f), Color.white);
                Words(new Rect(r.x, r.y + 70f, r.width, 28f), captions[i], 19, Cream, TextAnchor.MiddleCenter, 2f);
            }
            // what starts it
            var prompt = PlayerGate.Waiting(_input, _progress.Game == 1 ? SliceStrings.KeyboardHelp : SwordStrings.KeyboardHelp);
            if (_input != null && _input.Gestures != null) _input.Gestures.PlacementShownFrame = Time.frameCount;
            if (Mode != 0 && _pass != HudPass.Words) TwoPlayerReady(w);
            if (prompt.Title != null && Mode == 0)
            {
                // between the left column and the skeleton mirror's corner, as wide as fits
                float pcap = Mathf.Min(38f, 780f / Mathf.Max(1f, LettersWidth(prompt.Title, 1f)));
                Letters(prompt.Title, new Vector2(w / 2f + 145f, 1004f), pcap, prompt.Colour == Color.white ? Sun : prompt.Colour, wave: 0.03f);
                if (!string.IsNullOrEmpty(prompt.Subtitle)) Words(new Rect(0f, 1030f, w, 44f), prompt.Subtitle, 24, Color.white, TextAnchor.MiddleCenter, 2f);
            }
        }

        /// <summary>A row of the map's menu (px).</summary>
        const float RowH = 52f;

        /// <summary>Two players: a plaque each at the bottom (left, right: where they stand), lit when that player is there
        /// and when their hands are up.</summary>
        void TwoPlayerReady(float w)
        {
            for (int k = 0; k < 2; k++)
            {
                var s = _slots[k];
                var r = new Rect(k == 0 ? w * 0.5f - 430f : w * 0.5f + 30f, 972f, 400f, 100f);
                var c = k == 0 ? Coral : Sky;
                Nine("plaque", r, 30f, 48f, s.Present ? Color.white : new Color(0.7f, 0.7f, 0.7f, 0.85f));
                Pic("disc", new Rect(r.x + 14f, r.y + 14f, 72f, 72f), s.Present ? c : new Color(1f, 1f, 1f, 0.25f));
                Pic(s.Ready ? "arms_up" : "swing", new Rect(r.x + 18f, r.y + 14f, 68f, 68f), s.Present ? Color.white : new Color(1f, 1f, 1f, 0.35f));
                Letters(SwordStrings.Player(k + 1), new Vector2(r.x + 108f, r.y + 34f), 28f, s.Present ? Color.white : new Color(1f, 1f, 1f, 0.45f),
                        SwordLettering.Align.Left);
                Words(new Rect(r.x + 106f, r.y + 54f, r.width - 120f, 36f), s.Ready ? SwordStrings.Ready : CommonStrings.RaiseHands, 22, s.Ready ? Leaf : Cream,
                      TextAnchor.MiddleLeft, 2f);
            }
        }

        void RowLine(Rect panel, int i, Row row, string label, string value)
        {
            float ry = panel.y + 14f + i * RowH;
            bool selected = _row == row;
            if (selected) Nine("plaque", new Rect(panel.x + 14f, ry - 2f, panel.width - 28f, RowH + 2f), 24f, 48f, new Color(1f, 0.92f, 0.7f));
            Words(new Rect(panel.x + 34f, ry, 240f, RowH - 4f), label, 29, selected ? Sun : new Color(1f, 0.94f, 0.84f, 0.9f), TextAnchor.MiddleLeft, selected ? 2f : 0f);
            Words(new Rect(panel.x + 260f, ry, panel.width - 280f, RowH - 4f), (selected ? "‹  " : "") + value + (selected ? "  ›" : ""), 29,
                  Color.white, TextAnchor.MiddleLeft, selected ? 2f : 0f);
        }

        void Stars(Vector2 at, int n, float size)
        {
            for (int i = 0; i < 3; i++)
                Pic("star", new Rect(at.x + i * size * 1.08f, at.y, size, size), i < n ? Sun : new Color(0.4f, 0.28f, 0.18f, 0.35f));
        }

        /// <summary>The climb on the right, on a scroll: the four places from the lake at the bottom to the clouds at the top,
        /// each its medallion and name, its duels as little shields (won: gold, open: white, closed: dim), the champions'
        /// with a star, the chosen duel ringed, a pennant for each champion beaten, an inked path between the places. It ends
        /// above the skeleton mirror's corner (bottom right, from y 758 of 1080, while it shows on the map).</summary>
        void DrawClimb(float w)
        {
            float x0 = w - 540f, top = 54f, rowH = 166f;
            var panel = new Rect(x0, top - 18f, 500f, rowH * SwordCampaign.Stages.Length + 28f);
            Nine("parchment", panel, 48f, 64f, Color.white);
            for (int s = 0; s < SwordCampaign.Stages.Length; s++)
            {
                int row = SwordCampaign.Stages.Length - 1 - s;
                float y = top + row * rowH;
                bool banner = _progress.Banner(Difficulty, s);
                bool open = _progress.Unlocked(Difficulty, s * SwordCampaign.FightsPerStage);
                var crestAt = new Vector2(x0 + 78f, y + 70f);
                // the inked path down to the place below (dots)
                if (row < SwordCampaign.Stages.Length - 1)
                    for (int d = 0; d < 4; d++)
                        Pic("disc", new Rect(crestAt.x - 5f, y + 128f + d * 15f, 10f, 10f), new Color(Ink.r, Ink.g, Ink.b, open ? 0.7f : 0.3f));
                PlaceCrest(s, crestAt, 56f, open ? Color.white : new Color(0.75f, 0.72f, 0.7f, 0.6f));
                Letters(SwordStrings.Stage(s), new Vector2(x0 + 150f, y + 34f), 34f, banner ? Sun : open ? Color.white : new Color(0.8f, 0.78f, 0.76f, 0.7f),
                        SwordLettering.Align.Left, banner);
                Words(new Rect(x0 + 150f, y + 56f, 330f, 34f), SwordStrings.StageLine(s), 20, new Color(Ink.r, Ink.g, Ink.b, open ? 0.95f : 0.5f), TextAnchor.MiddleLeft, 0f);
                if (banner) Pic("pennant", new Rect(x0 + 142f, y + 92f, 66f, 56f), Color.white);
                for (int i = 0; i < SwordCampaign.FightsPerStage; i++)
                {
                    int duel = s * SwordCampaign.FightsPerStage + i;
                    bool champ = i == SwordCampaign.FightsPerStage - 1;
                    float sw = champ ? 58f : 46f;
                    var c = new Vector2(x0 + 300f + i * 62f, y + 118f - (champ ? 4f : 0f));
                    var r = new Rect(c.x - sw / 2f, c.y - sw * 0.55f, sw, sw * 112f / 96f);
                    bool won = _progress.Won(Difficulty, duel), unlocked = _progress.Unlocked(Difficulty, duel);
                    if (duel == SelectedDuel && Mode != 1)
                    {
                        float pulse = 9f + 4f * Mathf.Sin(Time.unscaledTime * 5f);
                        Pic("disc", new Rect(c.x - sw / 2f - pulse, c.y - sw / 2f - pulse, sw + pulse * 2f, sw + pulse * 2f), new Color(Sky.r, Sky.g, Sky.b, 0.85f));
                    }
                    Pic("duel_shield", r, won ? Sun : unlocked ? Color.white : new Color(0.55f, 0.5f, 0.48f, 0.55f));
                    var ink = won ? new Color(0.45f, 0.25f, 0.05f) : unlocked ? Night : new Color(1f, 1f, 1f, 0.45f);
                    if (champ) Pic("star", new Rect(c.x - sw * 0.27f, c.y - sw * 0.26f, sw * 0.54f, sw * 0.54f), ink);
                    else Letters((duel + 1).ToString(), new Vector2(c.x, c.y + 2f), sw * 0.42f, won ? new Color(1f, 0.97f, 0.85f) : unlocked ? Color.white : new Color(0.8f, 0.8f, 0.8f, 0.5f));
                }
            }
        }

        // ------------------------------------------------------------------ the results

        void DrawResult(float w)
        {
            if (_duel == null) return;
            bool won = _duel.HeroWon;
            bool versus = _mode == 1;
            float cx = w * 0.75f;
            float pop = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(_phaseTime / 0.25f));
            var tint = won || versus ? Sun : Coral;
            Pic("burst", new Rect(cx - 320f * pop, 10f, 640f * pop, 290f * pop), new Color(tint.r, tint.g, tint.b, 0.3f), Time.unscaledTime * 8f);
            string head = versus ? SwordStrings.PlayerWon(_duel.Winner + 1) : won ? (_mode == 2 ? SwordStrings.WeWon : SwordStrings.YouWon) : SwordStrings.YouLost;
            float headCap = Mathf.Min(versus ? 88f : 116f, 860f / Mathf.Max(1f, LettersWidth(head, 1f)));
            // the crossed swords behind the title, its hilts clear of the score under it
            if (won || versus) Pic("crossed_swords", new Rect(cx - 130f, -6f, 260f, 260f), new Color(1f, 1f, 1f, Mathf.Clamp01(_phaseTime / 0.3f)));
            Letters(head, new Vector2(cx, 118f), headCap, won || versus ? Color.white : Coral2, SwordLettering.Align.Center, won || versus, _phaseTime, 0.015f,
                    won || versus ? 0.012f : 0f);
            Letters($"{_duel.Hero.Wins} - {_duel.Foe.Wins}", new Vector2(cx, 262f), 46f, Color.white);
            var r = LastReward;
            var pills = new List<(string text, string icon)>();
            if (r != null && r.Won)
            {
                if (r.Champion) pills.Add((SwordStrings.Champion, "pennant"));
                else if (r.Banner) pills.Add((SwordStrings.NewPennant, "pennant"));
                if (r.NewSword >= 0) pills.Add((SwordStrings.NewSword, "sword"));
                if (r.NewOutfits.Count > 0) pills.Add((SwordStrings.NewOutfit, "star"));
            }
            float statsY = won && !versus ? 214f : 64f;
            float height = pills.Count > 0 ? statsY + 120f + 76f * ((pills.Count + 1) / 2) + 16f : statsY + 124f;
            var panel = new Rect(cx - 400f, 304f, 800f, height);
            Nine("parchment", panel, 56f, 64f, Color.white);
            Pic("seal", new Rect(panel.xMax - 96f, panel.y - 40f, 120f, 120f), Color.white, -12f);
            if (won && !versus)
            {
                string[] labels = { SwordStrings.StarWin, SwordStrings.StarDry, SwordStrings.StarClean };
                bool[] got = { true, _duel.Hero.Falls == 0, _duel.CleanRound };
                for (int i = 0; i < 3; i++)
                {
                    float x = panel.x + 134f + i * 266f;
                    float appear = Mathf.Clamp01((_phaseTime - 0.3f - i * 0.25f) / 0.2f);
                    float size = 112f * Mathf.Lerp(1.7f, 1f, appear);
                    if (appear > 0f)
                        Pic("star", new Rect(x - size / 2f, panel.y + 86f - size / 2f, size, size), got[i] ? Sun : new Color(0.45f, 0.32f, 0.2f, 0.35f),
                            (1f - appear) * 40f);
                    Words(new Rect(x - 132f, panel.y + 148f, 264f, 44f), labels[i], 22, got[i] ? Ink : new Color(Ink.r, Ink.g, Ink.b, 0.45f), TextAnchor.MiddleCenter, 0f);
                }
            }
            var h = versus ? _duel.Fighters[_duel.Winner] : _duel.Hero;
            Words(new Rect(panel.x, panel.y + statsY, panel.width, 50f), SwordStrings.Cuts(h.Landed, h.Thrown), 32, Ink, TextAnchor.MiddleCenter, 0f);
            Words(new Rect(panel.x, panel.y + statsY + 46f, panel.width, 50f), SwordStrings.Defences(h.Blocks, h.Dodges), 32, Ink, TextAnchor.MiddleCenter, 0f);
            for (int i = 0; i < pills.Count; i++)
            {
                int row = i / 2, inRow = Mathf.Min(2, pills.Count - row * 2);
                float px = cx + (i % 2 - (inRow - 1) * 0.5f) * 395f;
                var pr = new Rect(px - 185f, panel.y + statsY + 116f + row * 76f, 370f, 64f);
                Nine("plaque", pr, 30f, 48f, Color.white);
                Pic(pills[i].icon, new Rect(pr.x + 10f, pr.y - 6f, 74f, 74f), Color.white);
                Words(new Rect(pr.x + 80f, pr.y, pr.width - 90f, pr.height), pills[i].text, 26, Cream, TextAnchor.MiddleCenter, 2f);
            }
            if (_phaseTime > resultDelay)
            {
                float y = panel.yMax + 50f;
                string next = versus ? SwordStrings.Rematch : won ? SwordStrings.NextDuel : SwordStrings.TryAgain;
                Letters(next, new Vector2(cx, y), Mathf.Min(42f, 900f / Mathf.Max(1f, LettersWidth(next, 1f))), Sun, wave: 0.025f);
                Words(new Rect(cx - 520f, y + 34f, 1040f, 50f), SwordStrings.BackToMap, 30, Color.white, TextAnchor.MiddleCenter, 2f);
            }
        }
    }
}
