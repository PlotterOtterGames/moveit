using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// Showdown's screens in Shpata!'s storybook look (the same sheet, lettering and batch as the duel's): the hero's crest and
    /// hearts top left, the stage's waves as little shields and the champion's star on a walnut board in the top middle (the
    /// champion's crest and its life as planks once it's on the walkway), the combo counted top right, the super's sword
    /// bottom left; the map's card and the path's scroll; the results on a sealed parchment.
    /// </summary>
    public sealed partial class SwordGame
    {
        int _sdShownCombo;
        float _sdComboPop;

        void DrawShowdown(float w)
        {
            if (_sd == null) return;
            if (_sdStage == SdStage.Result)
            {
                DrawShowdownResult(w);
                return;
            }
            if (_hurtFlash > 0.01f) Pic("panel", new Rect(-60f, -60f, w + 120f, GameHud.Height + 120f), new Color(0.9f, 0.1f, 0.15f, _hurtFlash * 0.26f));
            if (_dodgeFlash > 0.01f) DodgeLines(w);
            if (_sd.HeroAct == Act.Super) SuperLines(w, _sd.HeroActTime);
            if (_superFlash > 0.01f) Pic("panel", new Rect(-60f, -60f, w + 120f, GameHud.Height + 120f), new Color(1f, 0.95f, 0.75f, _superFlash * 0.55f));
            ShowdownHearts();
            if (_sd.Wave >= _sdLevel.Waves.Length && _sd.BossEnemy != null) ShowdownBossBar(w);
            else ShowdownWaves(w);
            ShowdownCombo(w);
            ShowdownPower();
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
            else if (!UsingKeys) PlayerGate.DrawEdgeWarning(w, _input, 880f);
        }

        /// <summary>The hero's crest and its hearts (a lost one dark, the last one beating).</summary>
        void ShowdownHearts()
        {
            Crest(new Vector2(112f, 110f), 80f, 0, Sky);
            int max = _sdLevel.Hearts, now = _sd.Hearts;
            bool hearts = _ui.ContainsKey("heart");
            for (int i = 0; i < max; i++)
            {
                bool full = i < now;
                float beat = full && now == 1 ? 1f + 0.12f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)) : 1f;
                float s = 62f * beat;
                var r = new Rect(214f + i * 68f + 31f - s / 2f, 48f + 31f - s / 2f, s, s);
                var tint = full ? Color.white : new Color(0.25f, 0.18f, 0.22f, 0.7f);
                if (hearts) Pic("heart", r, tint);
                else Pic("disc", r, full ? Coral : tint);
            }
            Words(new Rect(214f, 114f, 520f, 40f), ShowdownStrings.Remaining(_sd.Remaining), 24, Color.white, TextAnchor.MiddleLeft, 3f);
        }

        /// <summary>The path's progress: a shield a wave (cut down: gold; this one: white, pulsing; to come: dim) and the
        /// champion's star at the end, on a walnut board.</summary>
        void ShowdownWaves(float w)
        {
            int n = _sdLevel.Waves.Length;
            const float pip = 54f, gap = 18f;
            float width = n * (pip + gap) + 70f + 60f;
            var board = new Rect(w / 2f - width / 2f, 20f, width, 96f);
            Nine("board", board, 34f, 48f, Color.white);
            float x = board.x + 34f;
            for (int i = 0; i < n; i++)
            {
                bool done = i < _sd.Wave || i == _sd.Wave && _sd.Phase == ShowdownPhase.Breather;
                bool now = i == _sd.Wave && !done;
                float pulse = now ? 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 5f) : 1f;
                float s = pip * pulse;
                var r = new Rect(x + pip / 2f - s / 2f, board.y + 20f + pip * 0.05f - (s - pip) / 2f, s, s * 112f / 96f);
                Pic("duel_shield", r, done ? Sun : now ? Color.white : new Color(0.55f, 0.5f, 0.48f, 0.55f));
                Letters((i + 1).ToString(), new Vector2(r.center.x, r.y + r.height * 0.42f), s * 0.42f, done ? new Color(0.45f, 0.25f, 0.05f) : now ? Night : new Color(1f, 1f, 1f, 0.45f));
                x += pip + gap;
            }
            Pic("star", new Rect(x + 4f, board.y + 14f, 66f, 66f), new Color(1f, 0.6f, 0.5f, 0.9f));
        }

        /// <summary>The champion on the walkway: its crest, its name on a ribbon, its life as planks.</summary>
        void ShowdownBossBar(float w)
        {
            var b = _sd.BossEnemy;
            var o = _sdLevel.Boss;
            var colour = SwordLooks.Opponent(o.Id).Colour;
            float bw = 640f;
            var board = new Rect(w / 2f - bw / 2f + 50f, 30f, bw, 92f);
            Nine("board", board, 34f, 48f, Color.white);
            Crest(new Vector2(board.x - 10f, board.y + 46f), 70f, 1, colour);
            Ribbon(new Rect(board.x + 80f, board.yMax - 18f, 380f, 52f), colour);
            Letters(o.Name.ToUpperInvariant(), new Vector2(board.x + 270f, board.yMax + 8f), Mathf.Min(30f, 340f / Mathf.Max(1f, LettersWidth(o.Name.ToUpperInvariant(), 1f))), Color.white);
            int max = Mathf.Max(1, b.MaxLife);
            float seg = (bw - 120f) / max;
            for (int i = 0; i < max; i++)
            {
                bool left = i < b.Life;
                var r = new Rect(board.x + 80f + i * seg, board.y + 22f, seg - 4f, 36f);
                Pic("plank", r, left ? Color.Lerp(Coral, Sun, i / (float)max * 0.4f) : new Color(0.2f, 0.14f, 0.12f, 0.6f));
            }
        }

        /// <summary>The combo top right, in gold, popping as it grows.</summary>
        void ShowdownCombo(float w)
        {
            int combo = _sd.Combo;
            if (combo != _sdShownCombo)
            {
                if (combo > _sdShownCombo) _sdComboPop = 1f;
                _sdShownCombo = combo;
            }
            _sdComboPop = Mathf.MoveTowards(_sdComboPop, 0f, Time.unscaledDeltaTime * 4f);
            if (combo < 2) return;
            float cap = 92f * (1f + 0.3f * _sdComboPop);
            var at = new Vector2(w - 190f, 88f);
            Pic("burst", new Rect(at.x - 150f, at.y - 100f, 300f, 200f), new Color(1f, 0.79f, 0.24f, 0.25f + 0.2f * _sdComboPop), Time.unscaledTime * 10f);
            Letters(combo.ToString(), at, cap, Color.white, SwordLettering.Align.Center, true);
            Letters(ShowdownStrings.ComboLabel, new Vector2(at.x, at.y + 66f), 30f, Sun);
        }

        /// <summary>The super's sword bottom left (the duel's gauge).</summary>
        void ShowdownPower()
        {
            bool full = _sd.Power >= 1f;
            float pulse = full ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f) : 0f;
            const float hiltW = 108f, hiltH = 95f, bladeW = 480f, bladeH = 84f, y = 970f, x0 = 40f;
            var hilt = new Rect(x0, y, hiltW, hiltH);
            var blade = new Rect(x0 + hiltW - 22f, y + (hiltH - bladeH) / 2f, bladeW, bladeH);
            if (full) Pic("disc", new Rect(blade.x - 30f, blade.y - 20f, blade.width + 60f, blade.height + 40f), new Color(1f, 0.8f, 0.3f, 0.18f + 0.18f * pulse));
            Pic("gauge_blade", blade, Color.white);
            PicPart("gauge_fill", blade, Mathf.Clamp01(_sd.Power), full ? Color.Lerp(Color.white, new Color(1f, 1f, 0.85f), pulse) : new Color(1f, 1f, 1f, 0.92f));
            Pic("gauge_hilt", hilt, Color.white);
            if (full)
            {
                float ts = 70f + 26f * pulse;
                Pic("twinkle", new Rect(blade.xMax - 18f - ts / 2f, blade.center.y - ts / 2f, ts, ts), Color.white, Time.unscaledTime * 90f);
                if (_sd.HeroAct is Act.Ready or Act.Strike)
                    Pic("arms_up", new Rect(x0 + hiltW + bladeW, 918f - pulse * 10f, 120f, 120f), Sun);
            }
            Letters("SUPER", new Vector2(x0 + 30f, y - 18f), 26f, full ? Sun : Color.white, SwordLettering.Align.Left);
        }

        // ------------------------------------------------------------------ the map

        /// <summary>The map's card with Showdown chosen: the stage's place, its name, what it brings, its stars.</summary>
        void DrawShowdownCard(Rect card)
        {
            int stage = ShowdownStageNow;
            bool open = _sdProgress.Unlocked(Difficulty, stage);
            PlaceCrest(stage, new Vector2(card.x + 92f, card.y + 86f), 58f, open ? Color.white : new Color(0.75f, 0.72f, 0.7f, 0.7f));
            Words(new Rect(card.x + 170f, card.y + 22f, card.width - 190f, 36f),
                  $"{ShowdownStrings.Title.ToUpperInvariant()} · {ShowdownStrings.StageOf(stage + 1, ShowdownProgress.Stages)}", 26, Ink, TextAnchor.MiddleLeft, 0f);
            string name = SwordStrings.Stage(stage);
            Letters(name, new Vector2(card.x + 172f, card.y + 86f), Mathf.Min(44f, 300f / Mathf.Max(1f, LettersWidth(name, 1f))), Color.white,
                    SwordLettering.Align.Left, _sdProgress.Cleared(Difficulty, stage));
            Words(new Rect(card.x + 40f, card.y + 136f, card.width - 70f, 46f), open ? ShowdownStrings.StageTip(stage) : ShowdownStrings.Locked, 24, Ink,
                  TextAnchor.MiddleLeft, 0f);
            Stars(new Vector2(card.xMax - 160f, card.y + 18f), _sdProgress.StarsOf(Difficulty, stage), 42f);
        }

        /// <summary>The path on the scroll (the climb's place): the four places from the lake at the bottom to the clouds at
        /// the top, each its medallion, its champion waiting at its end, its stars; the chosen one ringed.</summary>
        void DrawShowdownPath(float w)
        {
            float x0 = w - 540f, top = 54f, rowH = 166f;
            int n = ShowdownProgress.Stages;
            var panel = new Rect(x0, top - 18f, 500f, rowH * n + 28f);
            Nine("parchment", panel, 48f, 64f, Color.white);
            for (int s = 0; s < n; s++)
            {
                int row = n - 1 - s;
                float y = top + row * rowH;
                bool cleared = _sdProgress.Cleared(Difficulty, s);
                bool open = _sdProgress.Unlocked(Difficulty, s);
                var crestAt = new Vector2(x0 + 78f, y + 70f);
                if (row < n - 1)
                    for (int d = 0; d < 4; d++)
                        Pic("disc", new Rect(crestAt.x - 5f, y + 128f + d * 15f, 10f, 10f), new Color(Ink.r, Ink.g, Ink.b, open ? 0.7f : 0.3f));
                if (s == ShowdownStageNow)
                {
                    float pulse = 66f + 5f * Mathf.Sin(Time.unscaledTime * 5f);
                    Pic("disc", new Rect(crestAt.x - pulse, crestAt.y - pulse, pulse * 2f, pulse * 2f), new Color(Sky.r, Sky.g, Sky.b, 0.85f));
                }
                PlaceCrest(s, crestAt, 56f, open ? Color.white : new Color(0.75f, 0.72f, 0.7f, 0.6f));
                Letters(SwordStrings.Stage(s), new Vector2(x0 + 150f, y + 34f), 34f, cleared ? Sun : open ? Color.white : new Color(0.8f, 0.78f, 0.76f, 0.7f),
                        SwordLettering.Align.Left, cleared);
                var boss = SwordCampaign.Stages[s].Opponents[SwordCampaign.FightsPerStage - 1];
                Words(new Rect(x0 + 150f, y + 56f, 330f, 34f), ShowdownStrings.AtTheEnd(boss.Name), 20, new Color(Ink.r, Ink.g, Ink.b, open ? 0.95f : 0.5f),
                      TextAnchor.MiddleLeft, 0f);
                Stars(new Vector2(x0 + 152f, y + 96f), _sdProgress.StarsOf(Difficulty, s), 40f);
                if (_sdProgress.BestCombo[_progress.Difficulty] > 0 && s == n - 1)
                    Words(new Rect(x0 + 300f, y + 98f, 190f, 36f), ShowdownStrings.BestCombo(_sdProgress.BestCombo[_progress.Difficulty]), 18,
                          new Color(Ink.r, Ink.g, Ink.b, 0.85f), TextAnchor.MiddleLeft, 0f);
            }
        }

        // ------------------------------------------------------------------ the results

        void DrawShowdownResult(float w)
        {
            bool won = _sd.Won;
            float t = _sdResultTime;
            float cx = w * 0.75f;
            float pop = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(t / 0.25f));
            var tint = won ? Sun : Coral;
            Pic("burst", new Rect(cx - 320f * pop, 10f, 640f * pop, 290f * pop), new Color(tint.r, tint.g, tint.b, 0.3f), Time.unscaledTime * 8f);
            string head = won ? ShowdownStrings.Cleared : SwordStrings.YouLost;
            float headCap = Mathf.Min(110f, 860f / Mathf.Max(1f, LettersWidth(head, 1f)));
            if (won) Pic("crossed_swords", new Rect(cx - 130f, -6f, 260f, 260f), new Color(1f, 1f, 1f, Mathf.Clamp01(t / 0.3f)));
            Letters(head, new Vector2(cx, 118f), headCap, won ? Color.white : Coral2, SwordLettering.Align.Center, won, t, 0.015f, won ? 0.012f : 0f);
            Letters(SwordStrings.Stage(_sdLevel.Stage), new Vector2(cx, 250f), 40f, Color.white);
            var r = _sdReward;
            var pills = new List<(string text, string icon)>();
            if (r != null)
            {
                if (r.PathDone) pills.Add((ShowdownStrings.PathDone, "pennant"));
                if (r.NewBestCombo) pills.Add((ShowdownStrings.NewBestCombo, "star"));
            }
            float statsY = won ? 214f : 64f;
            float height = statsY + 170f + (pills.Count > 0 ? 76f * ((pills.Count + 1) / 2) + 16f : 0f);
            var panel = new Rect(cx - 400f, 304f, 800f, height);
            Nine("parchment", panel, 56f, 64f, Color.white);
            Pic("seal", new Rect(panel.xMax - 96f, panel.y - 40f, 120f, 120f), Color.white, -12f);
            if (won)
            {
                string[] labels = { ShowdownStrings.StarCleared, ShowdownStrings.StarHearts(_sdLevel.HeartStar), ShowdownStrings.StarCombo(_sdLevel.ComboStar) };
                bool[] got = { true, _sd.HeartsLost <= _sdLevel.HeartStar, _sd.BestCombo >= _sdLevel.ComboStar };
                for (int i = 0; i < 3; i++)
                {
                    float x = panel.x + 134f + i * 266f;
                    float appear = Mathf.Clamp01((t - 0.3f - i * 0.25f) / 0.2f);
                    float size = 112f * Mathf.Lerp(1.7f, 1f, appear);
                    if (appear > 0f)
                        Pic("star", new Rect(x - size / 2f, panel.y + 86f - size / 2f, size, size), got[i] ? Sun : new Color(0.45f, 0.32f, 0.2f, 0.35f),
                            (1f - appear) * 40f);
                    Words(new Rect(x - 132f, panel.y + 148f, 264f, 44f), labels[i], 22, got[i] ? Ink : new Color(Ink.r, Ink.g, Ink.b, 0.45f), TextAnchor.MiddleCenter, 0f);
                }
            }
            Words(new Rect(panel.x, panel.y + statsY, panel.width, 50f), ShowdownStrings.DownCount(_sd.KnockedOut, _sdLevel.EnemyCount), 32, Ink, TextAnchor.MiddleCenter, 0f);
            Words(new Rect(panel.x, panel.y + statsY + 46f, panel.width, 50f), ShowdownStrings.BestCombo(_sd.BestCombo), 32, Ink, TextAnchor.MiddleCenter, 0f);
            Words(new Rect(panel.x, panel.y + statsY + 92f, panel.width, 50f), SwordStrings.Defences(_sd.Blocks, _sd.Dodges), 32, Ink, TextAnchor.MiddleCenter, 0f);
            for (int i = 0; i < pills.Count; i++)
            {
                int row = i / 2, inRow = Mathf.Min(2, pills.Count - row * 2);
                float px = cx + (i % 2 - (inRow - 1) * 0.5f) * 395f;
                var pr = new Rect(px - 185f, panel.y + statsY + 156f + row * 76f, 370f, 64f);
                Nine("plaque", pr, 30f, 48f, Color.white);
                Pic(pills[i].icon, new Rect(pr.x + 10f, pr.y - 6f, 74f, 74f), Color.white);
                Words(new Rect(pr.x + 80f, pr.y, pr.width - 90f, pr.height), pills[i].text, 26, Cream, TextAnchor.MiddleCenter, 2f);
            }
            if (t > resultDelay)
            {
                float y = panel.yMax + 50f;
                bool next = won && _sdLevel.Stage < ShowdownProgress.Stages - 1;
                string line = next ? ShowdownStrings.NextStage : ShowdownStrings.Again;
                Letters(line, new Vector2(cx, y), Mathf.Min(42f, 900f / Mathf.Max(1f, LettersWidth(line, 1f))), Sun, wave: 0.025f);
                Words(new Rect(cx - 520f, y + 34f, 1040f, 50f), SwordStrings.BackToMap, 30, Color.white, TextAnchor.MiddleCenter, 2f);
            }
        }
    }
}
