using UnityEngine;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// Speed Slice's HUD (2026-12-08), in Shpata!'s storybook style and its one batch: the arrow over the thing (gold with
    /// an ink outline, popping in, a soft glow behind it), the score in the lettering on a walnut board between the two
    /// crests, a seed a point under each name (ten to win), a caution count over a stunned knight's head, the calls and the
    /// reaction popups, the results on parchment; on the map its card, its rival row and its ladder.
    /// </summary>
    public sealed partial class SwordGame
    {
        static readonly Color SeedEmpty = new Color(0.18f, 0.12f, 0.08f, 0.55f);

        partial void SliceHud(float w)
        {
            if (_match == null) return;
            if (_split) Pic("seg", new Rect(w / 2f - 4f, 0f, 8f, GameHud.Height), new Color(0.12f, 0.08f, 0.06f, 0.95f));
            if (_sliceStage == SliceStage.Result)
            {
                SliceResult(w);
                return;
            }
            SliceScore(w);
            // the arrow over the thing, in each player's view
            if (_match.Phase is SlicePhase.Arrow || _match.Phase == SlicePhase.Cut && _match.PhaseTime < 0.3f)
            {
                SliceArrowAt(cam, _match.Way, w);
                if (_split && _cam2 != null) SliceArrowAt(_cam2, _match.Way, w);
            }
            for (int i = 0; i < 2; i++) SliceCaution(i);
            DrawPopups();
            DrawCalls(w);
            if (_pass == HudPass.Pictures) return;
            if (_paused) PlayerGate.DrawPaused(w, _input);
            else if (!UsingKeys && _mode == 0) PlayerGate.DrawEdgeWarning(w, _input, 880f);
        }

        string SliceName(int i)
        {
            if (_mode == 1) return SwordStrings.Player(i + 1);
            return i == 0 ? SwordStrings.Hero : SwordCampaign.Opponent(_sliceRival).Name.ToUpperInvariant();
        }

        Color SliceColour(int i)
        {
            if (i == 0) return _mode == 1 ? Coral : Sky;
            if (_mode == 1) return Sky;
            string id = SwordCampaign.Opponent(_sliceRival).Id;
            if (id != _colourOf)
            {
                _colourOf = id;
                _foeColour = SwordLooks.Opponent(id).Colour;
            }
            return _foeColour;
        }

        /// <summary>Both knights' crests and names in the top corners, a seed a point under each name, the score between them on
        /// walnut.</summary>
        void SliceScore(float w)
        {
            int toWin = _match.Level.PointsToWin;
            for (int i = 0; i < 2; i++)
            {
                bool right = i == 1;
                const float r = 80f, cy = 100f;
                float cx = right ? w - 104f : 104f;
                string name = SliceName(i);
                float cap = Mathf.Min(32f, 300f / Mathf.Max(1f, LettersWidth(name, 1f)));
                float rw = Mathf.Max(150f, LettersWidth(name, cap) + 84f);
                const float rh = 80f;
                float ry = cy - 58f;
                float rx = right ? cx - r + 12f - rw : cx + r - 12f;
                var colour = SliceColour(i);
                Ribbon(new Rect(rx, ry, rw, rh), colour);
                Letters(name, new Vector2(rx + rw / 2f, ry + rh / 2f), cap, Color.white);
                // the seeds: ten, filled as the points come (the newest pops)
                int points = _match.Sides[i].Points;
                const float seed = 26f, gap = 30f;
                float sx0 = right ? rx + rw - 30f - seed : rx + 30f;
                for (int k = 0; k < toWin; k++)
                {
                    float sx = right ? sx0 - k * gap : sx0 + k * gap;
                    var sr = new Rect(sx, ry + rh + 6f, seed, seed);
                    Pic("disc", new Rect(sr.x - 3f, sr.y - 3f, sr.width + 6f, sr.height + 6f), new Color(0.12f, 0.08f, 0.05f, 0.8f));
                    if (k < points)
                    {
                        bool newest = k == points - 1 && Time.unscaledTime - _scoredAt[i] < 0.4f;
                        float pop = newest ? 1f + 0.5f * (1f - (Time.unscaledTime - _scoredAt[i]) / 0.4f) : 1f;
                        var pr = new Rect(sr.center.x - seed * pop / 2f, sr.center.y - seed * pop / 2f, seed * pop, seed * pop);
                        Pic("disc", pr, colour);
                        Pic("twinkle", new Rect(pr.x + pr.width * 0.15f, pr.y + pr.height * 0.1f, pr.width * 0.45f, pr.height * 0.45f), new Color(1f, 1f, 1f, 0.7f));
                    }
                    else Pic("disc", sr, SeedEmpty);
                }
                Crest(new Vector2(cx, cy), r, i, colour);
            }
            // the score between them on a walnut board
            var board = new Rect(w / 2f - 150f, 26f, 300f, 118f);
            Nine("board", board, 40f, 48f, Color.white);
            int a = _match.Sides[0].Points, b = _match.Sides[1].Points;
            float bump0 = Time.unscaledTime - _scoredAt[0] < 0.3f ? 1.25f : 1f, bump1 = Time.unscaledTime - _scoredAt[1] < 0.3f ? 1.25f : 1f;
            Letters(a.ToString(), new Vector2(board.center.x - 70f, board.center.y), 66f * bump0, Color.white, SwordLettering.Align.Center, a >= toWin - 1);
            Letters(":", new Vector2(board.center.x, board.center.y - 4f), 54f, new Color(1f, 0.93f, 0.8f, 0.85f));
            Letters(b.ToString(), new Vector2(board.center.x + 70f, board.center.y), 66f * bump1, Color.white, SwordLettering.Align.Center, b >= toWin - 1);
            // how quick the last point's cut was, for a moment under the board
            float since = Time.unscaledTime - _pointAt;
            if (_lastScorer >= 0 && since < 1.8f)
            {
                var col = _lastScorer == 0 || _mode == 1 ? Sun : Coral2;
                col.a = Mathf.Clamp01((1.8f - since) / 0.3f);
                Words(new Rect(board.x - 60f, board.yMax + 4f, board.width + 120f, 40f), SliceStrings.Reaction(_lastReaction), 30, col, TextAnchor.MiddleCenter, 3f);
            }
        }

        /// <summary>The arrow over the thing as <paramref name="c"/> sees it: it pops in when shown and pulses, fades as the
        /// thing is cut.</summary>
        void SliceArrowAt(Camera c, SliceWay way, float w)
        {
            if (c == null || _sliceView == null) return;
            // above the thing (over it, it hid the thing)
            var at = (_sliceView.HasThing ? _sliceView.ThingCentre : _sliceView.StandTopWorld + Vector3.up * 0.25f) + Vector3.up * 0.5f;
            var sp = c.WorldToScreenPoint(at);
            if (sp.z <= 0f) return;
            var g = GameHud.FromScreen(sp);
            float age = Time.unscaledTime - _arrowShownAt;
            float pop = age < 0.12f ? Mathf.Lerp(0.3f, 1.18f, age / 0.12f) : age < 0.24f ? Mathf.Lerp(1.18f, 1f, (age - 0.12f) / 0.12f) : 1f + 0.035f * Mathf.Sin(age * 9f);
            float fade = _match.Phase == SlicePhase.Cut ? Mathf.Clamp01(1f - _match.PhaseTime / 0.3f) : 1f;
            // a smaller arrow in a split half
            float size = (_split ? 0.75f : 1f) * pop;
            SliceArrow(g, Degrees(way), size, fade);
        }

        /// <summary>The way's angle on the screen (GUI y points down).</summary>
        static float Degrees(SliceWay way) => way switch
        {
            SliceWay.Right => 0f,
            SliceWay.Left => 180f,
            SliceWay.Down => 90f,
            SliceWay.DownLeft => 135f,
            _ => 45f,
        };

        /// <summary>An arrow drawn as shapes in the batch: a soft glow, an ink outline, the gold body, a light band along its
        /// top; <paramref name="size"/> 1 = 300 px long.</summary>
        void SliceArrow(Vector2 c, float degrees, float size, float alpha)
        {
            if (_pass != HudPass.Pictures || alpha <= 0.01f || !_ui.TryGetValue("disc", out var disc)) return;
            var solid = disc.center;
            float L = 300f * size, T = 62f * size, H = 120f * size, W = 150f * size;
            float rad = degrees * Mathf.Deg2Rad;
            var ax = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            var ay = new Vector2(-ax.y, ax.x);
            Vector2 P(float x, float y) => c + ax * x + ay * y;
            void Shape(float grow, float dy, float tScale, Color col)
            {
                float t = T * tScale / 2f + grow, hw = W * tScale / 2f + grow * 1.6f;
                float x0 = -L / 2f - grow, xh = L / 2f - H + grow * 0.2f, x1 = L / 2f + grow * 1.6f;
                _hudBatch.Corners(P(x0, -t + dy), P(xh + 2f, -t + dy), P(xh + 2f, t + dy), P(x0, t + dy), solid, solid, solid, solid, col, false);
                _hudBatch.Corners(P(xh, -hw + dy), P(x1, dy), P(x1, dy), P(xh, hw + dy), solid, solid, solid, solid, col, false);
            }
            Pic("disc", new Rect(c.x - L * 0.75f, c.y - L * 0.75f, L * 1.5f, L * 1.5f), new Color(1f, 0.82f, 0.3f, 0.28f * alpha));
            Shape(6f, 5f, 1f, new Color(0.05f, 0.03f, 0.08f, 0.55f * alpha));            // its shadow
            Shape(9f, 0f, 1f, new Color(0.16f, 0.09f, 0.04f, alpha));                    // the ink outline
            Shape(0f, 0f, 1f, new Color(1f, 0.74f, 0.16f, alpha));                       // the gold
            Shape(-T * 0.18f, -T * 0.16f, 0.42f, new Color(1f, 0.95f, 0.66f, 0.85f * alpha));   // the light along its top
        }

        /// <summary>A stunned knight's caution: a red medallion over its head counting the seconds down, a ring draining.</summary>
        void SliceCaution(int i)
        {
            var side = _match.Sides[i];
            float left = (float)(side.StunnedUntil - _match.Time);
            if (left <= 0f || _views[i] == null) return;
            var c = i == 1 && _split && _cam2 != null ? _cam2 : cam;
            foreach (var view in _split && _cam2 != null ? new[] { cam, _cam2 } : new[] { c })
            {
                var sp = view.WorldToScreenPoint(_views[i].HeadPosition + Vector3.up * 0.62f);
                if (sp.z <= 0f) continue;
                var g = GameHud.FromScreen(sp);
                float k = Mathf.Clamp01(left / Mathf.Max(0.1f, _match.Level.Stun));
                float r = 46f;
                Pic("disc", new Rect(g.x - r - 6f, g.y - r - 6f, (r + 6f) * 2f, (r + 6f) * 2f), new Color(0.15f, 0.05f, 0.04f, 0.85f));
                Pic("disc", new Rect(g.x - r, g.y - r, r * 2f, r * 2f), Color.Lerp(new Color(1f, 0.55f, 0.25f), new Color(0.95f, 0.22f, 0.2f), k));
                // the ring: dots round it, as many as the time left
                int dots = 12;
                for (int d = 0; d < dots; d++)
                {
                    if (d >= Mathf.CeilToInt(k * dots)) break;
                    float a = (-90f + d * 360f / dots) * Mathf.Deg2Rad;
                    var p = g + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (r + 14f);
                    Pic("disc", new Rect(p.x - 6f, p.y - 6f, 12f, 12f), Sun);
                }
                Letters(Mathf.CeilToInt(left).ToString(), g + new Vector2(0f, 2f), 52f, Color.white);
            }
        }

        /// <summary>The results on parchment beside the winner: who won, the score, the cuts, how quick, what opened.</summary>
        void SliceResult(float w)
        {
            var me = _match.Sides[0];
            var them = _match.Sides[1];
            bool won = _match.Winner == 0;
            var card = new Rect(w - 760f, 150f, 680f, 640f);
            Nine("parchment", card, 48f, 64f, Color.white);
            string title = _mode == 1 ? SliceStrings.PlayerWon(_match.Winner + 1) : won ? SliceStrings.YouWon : SliceStrings.YouLost;
            Letters(title, new Vector2(card.center.x, card.y + 82f), Mathf.Min(64f, 560f / Mathf.Max(1f, LettersWidth(title, 1f))), Color.white,
                    SwordLettering.Align.Center, won || _mode == 1);
            // the two crests and the score between them
            float sy = card.y + 210f;
            Crest(new Vector2(card.x + 150f, sy), 70f, 0, SliceColour(0));
            Crest(new Vector2(card.xMax - 150f, sy), 70f, 1, SliceColour(1));
            Letters(SliceStrings.Score(me.Points, them.Points), new Vector2(card.center.x, sy), 72f, Color.white, SwordLettering.Align.Center, true);
            float y = card.y + 310f;
            Words(new Rect(card.x + 60f, y, card.width - 120f, 44f), SliceStrings.Cuts(me.Right, me.Wrong + me.Early), 30, Ink, TextAnchor.MiddleCenter, 0f);
            y += 50f;
            if (me.Right > 0)
            {
                Words(new Rect(card.x + 60f, y, card.width - 120f, 44f), $"{SliceStrings.Average(me.MeanReaction)}   ·   {SliceStrings.Fastest(me.BestReaction)}", 28,
                      Ink, TextAnchor.MiddleCenter, 0f);
                y += 50f;
            }
            if (_sliceReward != null)
            {
                string news = _sliceReward.LadderDone ? SliceStrings.LadderDone
                            : _sliceReward.NewRival >= 0 ? SliceStrings.NewRival(SwordCampaign.Opponent(_sliceReward.NewRival).Name)
                            : _sliceReward.NewRecord ? SliceStrings.NewRecord : null;
                if (news != null)
                {
                    var rr = new Rect(card.x + 70f, y + 10f, card.width - 140f, 70f);
                    Ribbon(rr, Sun);
                    Letters(news, rr.center, Mathf.Min(30f, (rr.width - 60f) / Mathf.Max(1f, LettersWidth(news, 1f))), Color.white);
                }
            }
            if (_phaseTime > resultDelay)
                Words(new Rect(card.x + 40f, card.yMax - 80f, card.width - 80f, 40f), SliceStrings.AgainOrMap, 24, new Color(Ink.r, Ink.g, Ink.b, 0.85f),
                      TextAnchor.MiddleCenter, 0f);
            DrawCalls(w);
        }

        // ------------------------------------------------------------------ the map

        partial void SliceRowLine(Rect panel, int i)
        {
            if (Mode == 1) RowLine(panel, i, Row.Duel, SwordStrings.PlaceRow, SwordStrings.Stage(PlaceNow));
            else
            {
                var o = SwordCampaign.Opponent(SliceRival);
                RowLine(panel, i, Row.Duel, SliceStrings.RivalRow, SliceStrings.RivalOf(o.Name, SliceRival + 1, SliceProgress.Rivals));
            }
        }

        /// <summary>The map's card with Speed Slice chosen: the rival in its crest, its name, the difficulty's tip, the
        /// quickest cut so far (two players: the place).</summary>
        partial void SliceMapCard(Rect card)
        {
            if (Mode == 1)
            {
                int place = PlaceNow;
                PlaceCrest(place, new Vector2(card.x + 92f, card.y + 86f), 58f, Color.white);
                Words(new Rect(card.x + 170f, card.y + 22f, card.width - 190f, 36f), $"{SliceStrings.Title} · {SwordStrings.Players(1)}", 26, Ink, TextAnchor.MiddleLeft, 0f);
                Letters(SwordStrings.Stage(place), new Vector2(card.x + 172f, card.y + 86f), 46f, Color.white, SwordLettering.Align.Left);
                Words(new Rect(card.x + 40f, card.y + 136f, card.width - 70f, 46f), SliceStrings.Tip(Difficulty), 24, Ink, TextAnchor.MiddleLeft, 0f);
                return;
            }
            int rival = SliceRival;
            var o = SwordCampaign.Opponent(rival);
            Crest(new Vector2(card.x + 92f, card.y + 86f), 62f, 1, SwordLooks.Opponent(o.Id).Colour);
            Words(new Rect(card.x + 170f, card.y + 22f, card.width - 190f, 36f),
                  $"{SliceStrings.Title} · {rival + 1}/{SliceProgress.Rivals}", 26, Ink, TextAnchor.MiddleLeft, 0f);
            string name = o.Name + (string.IsNullOrEmpty(o.Title) ? "" : " " + o.Title);
            float cap = Mathf.Min(44f, 430f / Mathf.Max(1f, LettersWidth(name, 1f)));
            Letters(name, new Vector2(card.x + 172f, card.y + 86f), cap, Color.white, SwordLettering.Align.Left, _slice.Beat(Difficulty, rival));
            string line = !_slice.Unlocked(Difficulty, rival) ? SliceStrings.Locked : SliceStrings.Tip(Difficulty);
            Words(new Rect(card.x + 40f, card.y + 136f, card.width - 70f, 46f), line, 24, Ink, TextAnchor.MiddleLeft, 0f);
            float best = _slice.Fastest[_progress.Difficulty];
            if (!float.IsPositiveInfinity(best))
                Words(new Rect(card.xMax - 290f, card.y + 18f, 260f, 34f), SliceStrings.Fastest(best), 22, Ink, TextAnchor.MiddleRight, 0f);
            if (_slice.Beat(Difficulty, rival)) Pic("star", new Rect(card.xMax - 70f, card.y + 52f, 46f, 46f), Sun);
        }

        /// <summary>The ladder on the right, on a scroll, like the climb's: the four places and their three knights each, from
        /// the lake at the bottom: beaten gold, open white, still closed dim; the chosen one ringed; the rule at the bottom.</summary>
        partial void SliceMapScroll(float w)
        {
            float x0 = w - 540f, top = 54f, rowH = 158f;
            var panel = new Rect(x0, top - 18f, 500f, rowH * SwordCampaign.Stages.Length + 80f);
            Nine("parchment", panel, 48f, 64f, Color.white);
            for (int s = 0; s < SwordCampaign.Stages.Length; s++)
            {
                int row = SwordCampaign.Stages.Length - 1 - s;
                float y = top + row * rowH;
                bool open = _slice.Unlocked(Difficulty, s * SwordCampaign.FightsPerStage);
                var crestAt = new Vector2(x0 + 78f, y + 66f);
                if (row < SwordCampaign.Stages.Length - 1)
                    for (int d = 0; d < 4; d++)
                        Pic("disc", new Rect(crestAt.x - 5f, y + 122f + d * 14f, 10f, 10f), new Color(Ink.r, Ink.g, Ink.b, open ? 0.7f : 0.3f));
                PlaceCrest(s, crestAt, 54f, open ? Color.white : new Color(0.75f, 0.72f, 0.7f, 0.6f));
                Letters(SwordStrings.Stage(s), new Vector2(x0 + 150f, y + 34f), 32f, open ? Color.white : new Color(0.8f, 0.78f, 0.76f, 0.7f), SwordLettering.Align.Left);
                for (int i = 0; i < SwordCampaign.FightsPerStage; i++)
                {
                    int n = s * SwordCampaign.FightsPerStage + i;
                    const float sw = 50f;
                    var c = new Vector2(x0 + 190f + i * 96f, y + 104f);
                    var r = new Rect(c.x - sw / 2f, c.y - sw * 0.55f, sw, sw * 112f / 96f);
                    bool beat = _slice.Beat(Difficulty, n), unlocked = _slice.Unlocked(Difficulty, n);
                    if (n == SliceRival && Mode != 1)
                    {
                        float pulse = 9f + 4f * Mathf.Sin(Time.unscaledTime * 5f);
                        Pic("disc", new Rect(c.x - sw / 2f - pulse, c.y - sw / 2f - pulse, sw + pulse * 2f, sw + pulse * 2f), new Color(Sky.r, Sky.g, Sky.b, 0.85f));
                    }
                    Pic("duel_shield", r, beat ? Sun : unlocked ? Color.white : new Color(0.55f, 0.5f, 0.48f, 0.55f));
                    Letters((n + 1).ToString(), new Vector2(c.x, c.y + 2f), sw * 0.42f, beat ? new Color(1f, 0.97f, 0.85f) : unlocked ? Color.white : new Color(0.8f, 0.8f, 0.8f, 0.5f));
                }
            }
            Words(new Rect(x0 + 40f, panel.yMax - 62f, 420f, 40f), SliceStrings.HowTo, 20, Ink, TextAnchor.MiddleLeft, 0f);
        }
    }
}
