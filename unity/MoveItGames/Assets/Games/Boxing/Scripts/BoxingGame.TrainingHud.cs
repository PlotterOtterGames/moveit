using UnityEngine;

namespace MoveIt.Games.Boxing
{
    /// <summary>
    /// The trainings' screens (2026-12-07), in the fight's comic style (the cards, our lettering, tools/boxing's sheet):
    /// <list type="bullet">
    /// <item><b>a drill</b>: the score on a card at the top left (the drill's badge, the best under it), the clock in the
    /// middle, on the right what the drill counts (dodging: the hits left as balls and the level; the mitts: the punches in a
    /// row; the sandbag: the combo and the punches), the calls, popups where things happen ("+1", "Bukur!", "+14"), and on
    /// the mitts a little figure over each open mitt showing its punch (until the hero has punched a few);</item>
    /// <item><b>its results</b>: on the screen's right (the camera on the hero from the front): the drill, the score, the
    /// medal (or what the next one needs), a new best, what was done;</item>
    /// <item><b>the map</b> with a drill chosen: the three drills on the right instead of the climb (each its best and
    /// medal), the drill's card, its rows and its moves.</item>
    /// </list>
    /// </summary>
    public sealed partial class BoxingGame
    {
        static string DrillIcon(DrillKind k) => k switch { DrillKind.Dodge => "drill_dodge", DrillKind.Mitts => "drill_mitts", _ => "drill_bag" };

        static string MoveFigure(Blow b) => b switch { Blow.Hook => "hook", Blow.Uppercut => "upper", _ => "punch" };

        int _drillClockSecs = -1, _drillScoreShown = -1;
        string _drillClock = "", _drillScore = "";

        void DrawDrill(float w)
        {
            if (_drill == null) return;
            if (_drillStage == DrillStage.Result)
            {
                DrawDrillResult(w);
                return;
            }
            DrillTop(w);
            if (_drill is MittsDrill m) MittBadges(m);
            DrawPopups();
            DrawCalls(w);
            if (_pass == HudPass.Pictures) return;
            if (_paused) PlayerGate.DrawPaused(w, _input);
            else if (!UsingKeys) PlayerGate.DrawEdgeWarning(w, _input, 880f);
        }

        /// <summary>The mitts' judgements (good, the closed mitt's "no") at the mitt.</summary>
        void DrawPopups()
        {
            foreach (var p in _popups)
            {
                var screen = cam.WorldToScreenPoint(p.World);
                if (screen.z <= 0f) continue;
                var g = GameHud.FromScreen(screen);
                var c = p.Color;
                c.a = Mathf.Clamp01(1.3f - p.Age);
                float grow = p.Age < 0.12f ? Mathf.Lerp(1.6f, 1f, p.Age / 0.12f) : 1f;
                g.y = Mathf.Clamp(g.y, 220f, 880f);
                Letters(p.Text, g, 38f * grow, c, tilt: 3f);
            }
        }

        /// <summary>The score, the clock and what the drill counts.</summary>
        void DrillTop(float w)
        {
            var k = _drill.Kind;
            // the score: the drill's badge, the score, the best
            var card = new Rect(40f, 34f, 430f, 150f);
            Card(card, Navy(0.92f), 30f);
            Pic(DrillIcon(k), new Rect(card.x + 16f, card.y + 18f, 114f, 114f), Color.white);
            Words(new Rect(card.x + 146f, card.y + 12f, 260f, 34f), BoxingStrings.Score, 24, Sky, TextAnchor.MiddleLeft, 0f);
            if (_drill.Score != _drillScoreShown)
            {
                _drillScoreShown = _drill.Score;
                _drillScore = _drill.Score.ToString();
            }
            Letters(_drillScore, new Vector2(card.x + 146f, card.y + 82f), 56f, Color.white, BoxingLettering.Align.Left, gold: true);
            int best = _progress.DrillBest[(int)k];
            if (best > 0) Words(new Rect(card.x + 146f, card.y + 112f, 270f, 32f), BoxingStrings.Best(best), 22, Cream, TextAnchor.MiddleLeft, 0f);
            // the clock (dodging: until the coach tires)
            var r = new Rect(w / 2f - 120f, 24f, 240f, 108f);
            Card(r, Navy(0.94f), 34f);
            Panel(new Rect(r.x + 8f, r.y + 8f, r.width - 16f, 32f), new Color(Sun.r, Sun.g, Sun.b, 0.95f), 16f);
            Words(new Rect(r.x, r.y + 8f, r.width, 32f), BoxingStrings.DrillName(k).ToUpperInvariant(), 22, Night, TextAnchor.MiddleCenter, 0f);
            int secs = Mathf.CeilToInt(_drill.TimeLeft);
            if (secs != _drillClockSecs)
            {
                _drillClockSecs = secs;
                _drillClock = $"{secs / 60}:{secs % 60:00}";
            }
            bool hurry = secs <= 5 && _drill.Phase == DrillPhase.Running && !_drill.TimeIsUp && k != DrillKind.Dodge;
            Letters(_drillClock, new Vector2(r.center.x, r.y + 76f), 40f, hurry ? Coral : Color.white);
            // what the drill counts, on the right
            var side = new Rect(w - 430f, 34f, 390f, 150f);
            switch (_drill)
            {
                case DodgeDrill d:
                {
                    Card(side, Navy(0.92f), 30f);
                    Words(new Rect(side.x + 24f, side.y + 12f, 340f, 34f), BoxingStrings.Level, 24, Sky, TextAnchor.MiddleLeft, 0f);
                    Letters((d.Level + 1).ToString(), new Vector2(side.x + 24f, side.y + 82f), 56f, Color.white, BoxingLettering.Align.Left, gold: true);
                    // the hits left: three balls, a hit one dim and crossed
                    for (int i = 0; i < DodgeDrill.Lives; i++)
                    {
                        bool gone = i >= DodgeDrill.Lives - d.Hits;
                        var b = new Rect(side.x + 130f + i * 82f, side.y + 46f, 72f, 72f);
                        Pic("ball", b, gone ? new Color(1f, 1f, 1f, 0.22f) : Color.white);
                        if (gone) Pic("seg", new Rect(b.center.x - 4f, b.y - 4f, 8f, b.height + 8f), new Color(Coral.r, Coral.g, Coral.b, 0.9f), 40f);
                    }
                    break;
                }
                case MittsDrill m when m.Streak >= 2:
                    Card(side, Navy(0.92f), 30f);
                    Words(new Rect(side.x + 24f, side.y + 12f, 340f, 34f), BoxingStrings.Streak, 24, Sky, TextAnchor.MiddleLeft, 0f);
                    Letters($"×{m.Streak}", new Vector2(side.x + 24f, side.y + 82f), 56f, Color.white, BoxingLettering.Align.Left, gold: m.Streak >= 5);
                    break;
                case BagDrill b:
                {
                    Card(side, Navy(0.92f), 30f);
                    Words(new Rect(side.x + 24f, side.y + 12f, 340f, 34f), BoxingStrings.Combo, 24, Sky, TextAnchor.MiddleLeft, 0f);
                    float mult = 1f + BagDrill.ComboStep * Mathf.Min(Mathf.Max(0, b.Combo - 1), BagDrill.ComboMax);
                    bool live = Time.time - _bagLastHitAt < BagDrill.ComboGap;
                    Letters(live ? $"×{mult:0.0}" : "×1.0", new Vector2(side.x + 24f, side.y + 82f), 56f, live && mult >= 2f ? Coral : Color.white,
                            BoxingLettering.Align.Left, gold: live && mult > 1f && mult < 2f);
                    Words(new Rect(side.x + 24f, side.y + 112f, 340f, 32f), BoxingStrings.Punches(b.Punches), 22, Cream, TextAnchor.MiddleLeft, 0f);
                    break;
                }
            }
        }

        float _bagLastHitAt = -10f;

        /// <summary>Over each open mitt, a little figure doing its punch (the first calls; then the mitt's own turn tells).</summary>
        void MittBadges(MittsDrill m)
        {
            var c = m.Current;
            if (c == null || c.Resolved || m.CallsDone >= 12 || _training == null) return;
            float age = (float)(m.Time - c.ShownAt);
            float a = Mathf.Clamp01(age / 0.2f);
            for (int i = 0; i < c.Mitts.Count; i++)
            {
                var mitt = c.Mitts[i];
                if (!mitt.Open || mitt.Hit) continue;
                var screen = cam.WorldToScreenPoint(_training.MittPosition(mitt.Right ? 0 : 1) + Vector3.up * 0.2f);
                if (screen.z <= 0f) continue;
                var g = GameHud.FromScreen(screen);
                float s = 92f * (1f + 0.06f * Mathf.Sin(Time.time * 7f));
                var r = new Rect(g.x - s / 2f, g.y - s - 18f, s, s);
                Pic("disc", r, new Color(CardNavy.r, CardNavy.g, CardNavy.b, 0.85f * a));
                // the figure faces the screen: a right hand's punch drawn mirrored
                Pic(MoveFigure(mitt.Blow), mitt.Right ? r : new Rect(r.xMax, r.y, -r.width, r.height), new Color(1f, 1f, 1f, a));
            }
        }

        // ------------------------------------------------------------------ the results

        void DrawDrillResult(float w)
        {
            var k = _drill.Kind;
            int medal = _drill.Medal;
            float cx = w * 0.75f;
            float pop = Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(_phaseTime / 0.25f));
            var tint = medal > 0 ? Sun : Sky;
            Pic("burst", new Rect(cx - 300f * pop, 22f, 600f * pop, 270f * pop), new Color(tint.r, tint.g, tint.b, 0.35f), Time.time * 8f);
            Letters(BoxingStrings.DrillName(k), new Vector2(cx, 110f), 76f * pop, Color.white, gold: true, age: _phaseTime, bounce: 0.025f);
            var panel = new Rect(cx - 400f, 210f, 800f, 470f);
            Card(panel, Navy(0.92f), 40f);
            // the score, big
            Words(new Rect(panel.x, panel.y + 18f, panel.width, 40f), BoxingStrings.Score, 28, Sky, TextAnchor.MiddleCenter, 0f);
            Letters(_drill.Score.ToString(), new Vector2(cx, panel.y + 118f), 92f, Color.white, gold: true, age: _phaseTime - 0.2f, bounce: 0.03f);
            // the medal, or what the next one needs
            float appear = Mathf.Clamp01((_phaseTime - 0.5f) / 0.25f);
            if (medal > 0)
            {
                float size = 150f * Mathf.Lerp(1.6f, 1f, appear);
                if (appear > 0f) Pic($"medal_{medal}", new Rect(panel.x + 70f + 75f - size / 2f, panel.y + 70f + 75f - size / 2f, size, size), Color.white,
                                     Mathf.Sin(Time.time * 2f) * 5f);
            }
            Words(new Rect(panel.x, panel.y + 196f, panel.width, 50f), BoxingStrings.Medal(medal), 36, medal > 0 ? Sun : Cream, TextAnchor.MiddleCenter, 0f);
            if (medal < 4)
                Words(new Rect(panel.x, panel.y + 240f, panel.width, 40f), BoxingStrings.ForNext(medal, Drill.MedalScores[(int)k][medal]), 26, Cream,
                      TextAnchor.MiddleCenter, 0f);
            // a new best (or the best)
            if (_drillNewBest)
            {
                float wave = Mathf.Clamp01((_phaseTime - 0.8f) / 0.2f);
                if (wave > 0f)
                {
                    Panel(new Rect(cx - 250f, panel.y + 292f, 500f, 64f), Coral, 32f);
                    Letters(BoxingStrings.NewBest, new Vector2(cx, panel.y + 324f), 36f * Mathf.Lerp(1.3f, 1f, wave), Color.white, gold: true, wave: 0.03f);
                }
            }
            else Words(new Rect(panel.x, panel.y + 300f, panel.width, 50f), BoxingStrings.Best(_progress.DrillBest[(int)k]), 30, Color.white, TextAnchor.MiddleCenter, 0f);
            string stats = _drill switch
            {
                DodgeDrill d => BoxingStrings.DodgeStats(d.Dodges, d.Hits, d.Level + 1),
                MittsDrill m => BoxingStrings.MittsStats(m.Perfects, m.Goods, m.Nos),
                BagDrill b => BoxingStrings.BagStats(b.Punches, b.Hardest, b.BestCombo),
                _ => "",
            };
            Words(new Rect(panel.x, panel.y + 380f, panel.width, 50f), stats, 30, Color.white, TextAnchor.MiddleCenter, 0f);
            if (_phaseTime > resultDelay)
            {
                float y = panel.yMax + 36f;
                Letters(BoxingStrings.DrillAgain, new Vector2(cx, y + 30f), 38f, Color.white, gold: true);
                Words(new Rect(cx - 520f, y + 70f, 1040f, 50f), BoxingStrings.BackToMap, 30, Color.white, TextAnchor.MiddleCenter, 2f);
            }
        }

        // ------------------------------------------------------------------ the map with a drill chosen

        /// <summary>The map with a drill chosen: the title, the drill's card, the rows (the mode, the outfit, the gloves),
        /// the drill's moves, the three drills on the right.</summary>
        void DrawDrillMap(float w)
        {
            var k = ChosenDrill;
            Letters(BoxingStrings.Title, new Vector2(62f, 88f), 86f, Color.white, BoxingLettering.Align.Left, gold: true, wave: 0.015f);
            Words(new Rect(66f, 140f, 900f, 50f), BoxingStrings.TrainingLine, 38, Color.white, TextAnchor.MiddleLeft, 3f);
            DrawDrills(w);
            // the chosen drill
            var card = new Rect(50f, 210f, 680f, 222f);
            Card(card, Navy(0.92f), 30f);
            Panel(new Rect(card.x + 30f, card.y + 9f, card.width - 60f, 8f), Sky, 4f);
            Pic(DrillIcon(k), new Rect(card.x + 22f, card.y + 26f, 104f, 104f), Color.white);
            Words(new Rect(card.x + 140f, card.y + 20f, card.width - 160f, 40f), BoxingStrings.Training.ToUpperInvariant(), 28, Sky, TextAnchor.MiddleLeft, 0f);
            Letters(BoxingStrings.DrillName(k), new Vector2(card.x + 140f, card.y + 94f), 46f, Color.white, BoxingLettering.Align.Left);
            Words(new Rect(card.x + 30f, card.y + 136f, card.width - 60f, 76f), BoxingStrings.DrillLine(k), 26, Cream, TextAnchor.MiddleLeft, 0f);
            int medal = _progress.DrillMedal(k);
            if (medal > 0) Pic($"medal_{medal}", new Rect(card.xMax - 116f, card.y + 18f, 96f, 96f), Color.white);
            // the rows
            var panel = new Rect(50f, 452f, 680f, 3 * RowHeight + 24f);
            Card(panel, Navy(0.92f), 30f);
            RowLine(panel, 0, Row.Mode, BoxingStrings.ModeRow, BoxingStrings.DrillName(k));
            string outfit = BoxingLooks.Outfits[_progress.Outfit].name;
            RowLine(panel, 1, Row.Outfit, BoxingStrings.OutfitRow, outfit);
            RowLine(panel, 2, Row.Gloves, BoxingStrings.GlovesRow, $"{_progress.Gloves + 1} / {BoxingProgress.GloveCount}");
            // the drill's moves
            float mx = 50f, my = panel.yMax + 18f;
            var (figures, captions) = k switch
            {
                DrillKind.Dodge => (new[] { "lean", "duck" }, new[] { BoxingStrings.MoveDodge, BoxingStrings.MoveDuck }),
                DrillKind.Mitts => (new[] { "punch", "hook", "upper" }, new[] { BoxingStrings.MovePunch, BoxingStrings.MoveHook, BoxingStrings.MoveUpper }),
                _ => (new[] { "punch", "hook", "upper" }, new[] { BoxingStrings.MovePunch, BoxingStrings.MoveHook, BoxingStrings.MoveUpper }),
            };
            for (int i = 0; i < figures.Length; i++)
            {
                var r = new Rect(mx + i * 136f, my, 128f, 150f);
                Card(r, Navy(0.82f), 22f);
                Pic(figures[i], new Rect(r.x + 14f, r.y + 6f, 100f, 100f), Color.white);
                Words(new Rect(r.x, r.y + 102f, r.width, 44f), captions[i], 22, Cream, TextAnchor.MiddleCenter, 0f);
            }
            var prompt = PlayerGate.Waiting(_input, BoxingStrings.KeyboardHelpTraining);
            if (_input != null && _input.Gestures != null) _input.Gestures.PlacementShownFrame = Time.frameCount;
            if (prompt.Title != null)
            {
                Words(new Rect(0f, 960f, w, 64f), prompt.Title, 46, prompt.Colour, TextAnchor.MiddleCenter, 4f);
                if (!string.IsNullOrEmpty(prompt.Subtitle)) Words(new Rect(0f, 1018f, w, 44f), prompt.Subtitle, 26, Color.white, TextAnchor.MiddleCenter, 2f);
            }
            Words(new Rect(58f, my + 156f, 900f, 34f), BoxingStrings.MenuHint, 22, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleLeft, 2f);
        }

        /// <summary>The three drills on the right (where the climb is otherwise): each its badge, its name, its best and medal,
        /// the chosen one ringed.</summary>
        void DrawDrills(float w)
        {
            float x0 = w - 640f, top = 60f, rowH = 250f;
            var panel = new Rect(x0, top - 14f, 600f, rowH * BoxingProgress.DrillCount + 20f);
            Card(panel, Navy(0.86f), 34f);
            for (int i = 0; i < BoxingProgress.DrillCount; i++)
            {
                var k = (DrillKind)i;
                float y = top + i * rowH;
                bool chosen = k == ChosenDrill;
                if (chosen)
                {
                    float pulse = 4f + 2f * Mathf.Sin(Time.time * 5f);
                    Panel(new Rect(x0 + 12f - pulse, y + 4f - pulse, 576f + pulse * 2f, rowH - 16f + pulse * 2f), new Color(Sky.r, Sky.g, Sky.b, 0.28f), 28f);
                }
                Pic(DrillIcon(k), new Rect(x0 + 26f, y + 24f, 150f, 150f), Color.white);
                Letters(BoxingStrings.DrillName(k), new Vector2(x0 + 196f, y + 62f), 36f, Color.white, BoxingLettering.Align.Left, gold: chosen);
                int best = _progress.DrillBest[i];
                Words(new Rect(x0 + 196f, y + 100f, 380f, 40f), best > 0 ? BoxingStrings.Best(best) : BoxingStrings.Medal(0), 26, Cream, TextAnchor.MiddleLeft, 0f);
                // the four medals, the ones won lit
                int medal = _progress.DrillMedal(k);
                for (int m = 1; m <= 4; m++)
                    Pic($"medal_{m}", new Rect(x0 + 196f + (m - 1) * 70f, y + 148f, 62f, 62f), m <= medal ? Color.white : new Color(0.3f, 0.32f, 0.45f, 0.55f));
            }
        }
    }
}
