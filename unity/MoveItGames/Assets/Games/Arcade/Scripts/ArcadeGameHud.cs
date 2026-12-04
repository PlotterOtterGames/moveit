using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>
    /// Lunapark!'s screen over the fair (the 3D rework of 2026-11-22), in one <see cref="HudBatch"/> draw from
    /// tools/arcade/hud_art.py's sheet, words included: in the hall each stall's name over its marquee, the chosen stall's
    /// card at the bottom (its move, its best and stars, how to start), the rows (players, one game or a party) and the
    /// tickets with the next plush; in a round the arcade's score plates (navy and gold, a border of chasing bulbs), the
    /// clock, the points popping up where they're won, banners (the frenzy, on fire, the hoop moving), Muri!'s coming
    /// shape, the countdown on its sunburst, the how-to card with its little figure, the results on a ticket card.
    /// </summary>
    public sealed partial class ArcadeGame
    {
        enum HudPass { Pictures, Words }

        static readonly Color Ink = new Color(0.23f, 0.15f, 0.28f), InkMuted = new Color(0.42f, 0.36f, 0.48f);
        static readonly Color Cream = new Color(1f, 0.965f, 0.9f), NightPanel = new Color(0.08f, 0.1f, 0.22f, 0.9f);
        public static readonly Color[] BoothColours =
        {
            ArcadeFx.Coral, ArcadeFx.Leaf, ArcadeFx.Grape, ArcadeFx.Sky, ArcadeFx.Sun, ArcadeFx.Orange, ArcadeFx.Pink,
        };
        static readonly string[] Icons = { "icon_whack", "icon_fruit", "icon_wall", "icon_catch", "icon_bird", "icon_hoops" };
        static readonly string[] HowTos = { "howto_whack", "howto_fruit", "howto_wall", "howto_catch", "howto_bird", "howto_hoops" };

        HudPass _pass;
        HudBatch _hud;
        Dictionary<string, Rect> _ui;
        Vector2 _uvPx;
        string _banner, _bannerSub;
        Color _bannerColour;
        float _bannerAt = -9f;

        bool MakeHud()
        {
            if (_hud != null) return true;
            if (art.uiSheet == null || art.uiJson == null) return false;
            _ui = SheetOf(art.uiJson);
            _uvPx = new Vector2(1f / art.uiSheet.width, 1f / art.uiSheet.height);
            _hud = new HudBatch(art.uiSheet, art.uiSheet);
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

        /// <summary>A banner across the middle (the frenzy, on fire, the hoop moving).</summary>
        void Announce(ArcadeEvent e)
        {
            switch (e.Kind)
            {
                case EventKind.Frenzy:
                    _banner = ArcadeStrings.Frenzy;
                    _bannerSub = ArcadeStrings.FrenzySub;
                    _bannerColour = ArcadeFx.Coral;
                    break;
                case EventKind.Fire:
                    _banner = ArcadeStrings.OnFire;
                    _bannerSub = ArcadeStrings.OnFireSub;
                    _bannerColour = ArcadeFx.Orange;
                    break;
                case EventKind.Stage:
                    _banner = e.Variant == 2 ? ArcadeStrings.BonusTime : ArcadeStrings.HoopMoves;
                    _bannerSub = e.Variant == 2 ? ArcadeStrings.BonusSub : null;
                    _bannerColour = e.Variant == 2 ? ArcadeFx.Sun : ArcadeFx.Sky;
                    break;
                default:
                    return;
            }
            if (e.Player == 0) _bannerAt = Time.time;
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            float w = GameHud.Begin();
            if (!MakeHud()) return;
            _hud.Clear();
            _pass = HudPass.Pictures;
            DrawScreen(w);
            _hud.Draw(GUI.matrix);
            _pass = HudPass.Words;
            DrawScreen(w);
        }

        void DrawScreen(float w)
        {
            switch (Current)
            {
                case Phase.Hall:
                    DrawHall(w);
                    break;
                case Phase.HowTo:
                    DrawHowTo(w);
                    break;
                case Phase.Countdown:
                    DrawPlaying(w);
                    DrawCountdown(w);
                    break;
                case Phase.Playing:
                    DrawPlaying(w);
                    DrawPopups();
                    DrawBanner(w);
                    if (_paused)
                    {
                        if (_pass == HudPass.Words)
                        {
                            if (RoundPlayers == 1) PlayerGate.DrawPaused(w, _input);
                            else
                                for (int p = 0; p < 2; p++)
                                    if (!_slots[p].Present) SportHud.Text(new Rect(0f, 500f + p * 70f, w, 60f), ArcadeStrings.ComeBack(p), 44, Color.white);
                        }
                    }
                    else if (RoundPlayers == 1 && !UsingKeys && _pass == HudPass.Words) PlayerGate.DrawEdgeWarning(w, _input);
                    break;
                case Phase.RoundEnd:
                    DrawPopups();
                    DrawResults(w);
                    break;
                case Phase.PartyEnd:
                    DrawPartyEnd(w);
                    break;
            }
            if (!string.IsNullOrEmpty(_toast) && Time.time < _toastUntil && Current != Phase.RoundEnd) Pill(w / 2f, 980f, _toast, ArcadeFx.Sun, 34);
        }

        // ---------------------------------------------------------------- pieces

        void Pic(string name, Rect r, Color tint, float degrees = 0f)
        {
            if (_pass != HudPass.Pictures || !_ui.TryGetValue(name, out var uv)) return;
            _hud.Image(r, uv, tint, degrees);
        }

        void Pic(string name, Vector2 centre, float size, Color tint, float degrees = 0f)
        {
            if (_pass != HudPass.Pictures || !_ui.TryGetValue(name, out var uv)) return;
            float aspect = uv.width / uv.height * (_uvPx.y / _uvPx.x);
            var r = aspect >= 1f ? new Rect(centre.x - size / 2f, centre.y - size / aspect / 2f, size, size / aspect)
                                 : new Rect(centre.x - size * aspect / 2f, centre.y - size / 2f, size * aspect, size);
            _hud.Image(r, uv, tint, degrees);
        }

        void Nine(string name, Rect r, Color tint, float corner, float texCorner)
        {
            if (_pass != HudPass.Pictures || !_ui.TryGetValue(name, out var uv)) return;
            corner = Mathf.Min(corner, Mathf.Min(r.width, r.height) * 0.5f);
            _hud.Nine(r, corner, uv, new Vector2(texCorner * _uvPx.x, texCorner * _uvPx.y), tint);
        }

        void Words(Rect r, string text, int size, Color colour, TextAnchor anchor = TextAnchor.MiddleCenter, float outline = 0f, bool bold = true,
                   float grow = 1f)
        {
            if (string.IsNullOrEmpty(text)) return;
            bool imgui = text.IndexOf('←') >= 0 || text.IndexOf('↑') >= 0 || text.IndexOf('→') >= 0 || text.IndexOf('↓') >= 0;
            if (_pass == HudPass.Pictures && !imgui) SportHud.Text(_hud, r, text, size, colour, anchor, outline, bold: bold, grow: grow);
            else if (_pass == HudPass.Words && imgui) SportHud.Text(r, text, Mathf.RoundToInt(size * grow), colour, anchor, outline);
        }

        /// <summary><paramref name="text"/> broken into lines no wider than <paramref name="width"/>.</summary>
        static List<string> Wrap(string text, int size, bool bold, float width)
        {
            var style = SportHud.Style(size, bold);
            var lines = new List<string>();
            string line = "";
            foreach (var word in (text ?? "").Split(' '))
            {
                string next = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && style.CalcSize(new GUIContent(next)).x > width)
                {
                    lines.Add(line);
                    line = word;
                }
                else line = next;
            }
            if (line.Length > 0) lines.Add(line);
            return lines;
        }

        /// <summary>Words wrapped to the width of <paramref name="r"/>, the lines centred on its height.</summary>
        void Paragraph(Rect r, string text, int size, Color colour, TextAnchor anchor = TextAnchor.MiddleLeft, bool bold = false, float outline = 0f)
        {
            if (string.IsNullOrEmpty(text)) return;
            var lines = Wrap(text, size, bold, r.width);
            float lh = size * 1.3f, y = r.center.y - lh * lines.Count / 2f;
            foreach (var l in lines)
            {
                Words(new Rect(r.x, y, r.width, lh), l, size, colour, anchor, outline, bold);
                y += lh;
            }
        }

        void Pill(float cx, float y, string text, Color colour, int size = 32)
        {
            float width = SportHud.Style(size, true).CalcSize(new GUIContent(text)).x + 70f;
            var r = new Rect(cx - width / 2f, y - size * 0.95f, width, size * 1.9f);
            Nine("pill", new Rect(r.x + 4f, r.y + 6f, r.width, r.height), new Color(0f, 0f, 0.1f, 0.35f), r.height / 2f, 46f);
            Nine("pill", r, colour, r.height / 2f, 46f);
            Words(r, text, size, Ink);
        }

        /// <summary>An arcade plate: navy and gold, bulbs round it (chasing when <paramref name="chase"/>).</summary>
        void Plate(Rect r, bool chase, float time)
        {
            Nine("plate", new Rect(r.x + 5f, r.y + 8f, r.width, r.height), new Color(0f, 0f, 0.1f, 0.4f), 44f, 92f);
            Nine("plate", r, Color.white, 44f, 92f);
            int across = Mathf.Max(3, Mathf.RoundToInt((r.width - 50f) / 34f)), down = Mathf.Max(1, Mathf.RoundToInt((r.height - 50f) / 34f));
            int n = 0;
            for (int k = 0; k <= across; k++)
            {
                float x = r.x + 25f + (r.width - 50f) * k / across;
                Bulb(new Vector2(x, r.y + 10f), time, n++, chase);
                Bulb(new Vector2(x, r.yMax - 10f), time, n++, chase);
            }
            for (int k = 1; k < down; k++)
            {
                float y = r.y + 25f + (r.height - 50f) * k / down;
                Bulb(new Vector2(r.x + 10f, y), time, n++, chase);
                Bulb(new Vector2(r.xMax - 10f, y), time, n++, chase);
            }
        }

        void Bulb(Vector2 at, float time, int k, bool chase)
        {
            bool on = !chase || ((int)(time * 7f) + k / 2) % 3 != 0;
            Pic(on ? "bulb_on" : "bulb_off", at, 15f, Color.white);
        }

        void Card(Rect r, Color band, float bandHeight)
        {
            Nine("card", new Rect(r.x + 8f, r.y + 12f, r.width, r.height), new Color(0f, 0f, 0.1f, 0.4f), 60f, 92f);
            Nine("card", r, Color.white, 60f, 92f);
            Nine("panel", new Rect(r.x + 22f, r.y + 22f, r.width - 44f, bandHeight), band, 36f, 60f);
        }

        void Stars(Vector2 centre, int earned, float size, float gap, float pop = 1f, float time = 0f)
        {
            for (int s = 0; s < 3; s++)
            {
                bool on = s < earned;
                var at = new Vector2(centre.x + (s - 1) * gap, centre.y - (s == 1 ? size * 0.18f : 0f));
                float scale = on ? Mathf.Clamp01(pop - s * 0.3f) : 1f;
                if (on && scale > 0f) Pic("glow", at, size * 1.6f * scale, new Color(1f, 0.85f, 0.4f, 0.45f));
                Pic(on ? "star" : "star_white", at, size * Mathf.Max(on ? scale : 1f, 0.05f), on ? Color.white : new Color(0.1f, 0.1f, 0.25f, 0.2f));
            }
        }

        bool ToGui(Vector3 world, out Vector2 gui)
        {
            gui = default;
            if (cam == null) return false;
            var s = cam.WorldToScreenPoint(world);
            if (s.z <= 0.1f) return false;
            float k = GameHud.Height / Screen.height;
            gui = new Vector2(s.x * k, (Screen.height - s.y) * k);
            return true;
        }

        // ---------------------------------------------------------------- the hall

        void DrawHall(float w)
        {
            float time = Time.time;
            // each stall's name over its marquee
            for (int i = 0; i <= ArcadeWorld.PrizeBooth; i++)
            {
                if (!ToGui(ArcadeWorld.MarqueeOf(i), out var at) || at.x < -200f || at.x > w + 200f) continue;
                bool chosen = i == Selected;
                string name = i < 6 ? ArcadeStrings.Name((Machine)i) : ArcadeStrings.Prizes;
                Words(new Rect(at.x - 260f, at.y - 40f, 520f, 80f), name, chosen ? 64 : 50, chosen ? Color.white : new Color(1f, 1f, 1f, 0.85f),
                      TextAnchor.MiddleCenter, 4f);
            }
            DrawMenu(w, time);
            DrawTickets(w, time);
            DrawChosen(w, time);
            // the arrows at the sides: there's more along the midway
            if (Selected > 0) Pic("arrow", new Vector2(56f, 560f), 64f, new Color(1f, 1f, 1f, 0.55f + 0.25f * Mathf.Sin(time * 4f)), 180f);
            if (Selected < ArcadeWorld.PrizeBooth) Pic("arrow", new Vector2(w - 56f, 560f), 64f, new Color(1f, 1f, 1f, 0.55f + 0.25f * Mathf.Sin(time * 4f)));
        }

        Rect MenuRect(float w) => new Rect(36f, 30f, 640f, 132f);

        void DrawMenu(float w, float time)
        {
            var r = MenuRect(w);
            Plate(r, false, time);
            bool camera = PlayerGate.State(_input) != GateState.NoService;
            for (int row = 0; row < 2; row++)
            {
                float y = r.y + 22f + row * 46f;
                bool focused = _menuRow == row + 1;
                Words(new Rect(r.x + 34f, y, 170f, 44f), row == 0 ? ArcadeStrings.PlayersRow : ArcadeStrings.GameRow, 24,
                      focused ? ArcadeFx.Sun : new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleLeft);
                for (int k = 0; k < 2; k++)
                {
                    bool on = row == 0 ? TwoPlayers == (k == 1) : PartyMode == (k == 1);
                    var chip = new Rect(r.x + 190f + k * 210f, y + 3f, 200f, 38f);
                    if (on) Nine("pill", chip, focused ? ArcadeFx.Sun : new Color(1f, 0.85f, 0.45f), 19f, 46f);
                    string text = row == 0 ? (k == 0 ? ArcadeStrings.OnePlayer : ArcadeStrings.TwoPlayers) : (k == 0 ? ArcadeStrings.OneGame : ArcadeStrings.Party);
                    bool usable = row == 1 || k == 0 || camera;
                    Words(chip, text, 20, on ? Ink : new Color(1f, 1f, 1f, usable ? 0.75f : 0.3f));
                }
            }
        }

        void DrawTickets(float w, float time)
        {
            var r = new Rect(w - 456f, 30f, 420f, 132f);
            Plate(r, false, time);
            // the ticket and the count on the top line, the next plush on the right; under them what's left to it, and
            // the bar (the count and its line used to overlap)
            Pic("ticket", new Vector2(r.x + 74f, r.y + 46f), 80f, Color.white, -8f);
            Words(new Rect(r.x + 124f, r.y + 16f, 170f, 58f), Progress.Tickets.ToString(), 46, ArcadeFx.Sun, TextAnchor.MiddleLeft);
            int next = Mathf.Min(Progress.PrizesWon, ArcadeProgress.Prizes - 1);
            bool all = Progress.ToNextPrize <= 0;
            if (!all) Pic("plush" + next, new Vector2(r.xMax - 62f, r.y + 50f), 76f, Color.white);
            Words(new Rect(r.x + 34f, r.y + 76f, r.width - 120f, 24f), all ? ArcadeStrings.AllPrizes : ArcadeStrings.ToNext(Progress.ToNextPrize), 18,
                  new Color(1f, 1f, 1f, 0.82f), TextAnchor.MiddleLeft, 0f, false);
            var bar = new Rect(r.x + 32f, r.y + 104f, r.width - 64f, 12f);
            Nine("pill", bar, new Color(1f, 1f, 1f, 0.15f), 6f, 46f);
            int from = Progress.PrizesWon == 0 ? 0 : ArcadeProgress.PrizeAt[Mathf.Min(Progress.PrizesWon, ArcadeProgress.Prizes) - 1];
            int to = all ? 1 : ArcadeProgress.PrizeAt[Progress.PrizesWon];
            float k = all ? 1f : Mathf.Clamp01((Progress.Tickets - from) / (float)Mathf.Max(1, to - from));
            if (k > 0.02f) Nine("pill", new Rect(bar.x, bar.y, Mathf.Max(bar.height, bar.width * k), bar.height), ArcadeFx.Sun, 6f, 46f);
        }

        /// <summary>A hint on a dark rounded panel (white words over the busy fair were hard to read).</summary>
        void Hint(Rect r, string text, int size, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            if (string.IsNullOrEmpty(text)) return;
            float width = Mathf.Min(r.width, SportHud.Style(size, true).CalcSize(new GUIContent(text)).x + 64f);
            float x = anchor == TextAnchor.MiddleLeft ? r.x : anchor == TextAnchor.MiddleRight ? r.xMax - width : r.center.x - width / 2f;
            var panel = new Rect(x, r.y, width, r.height);
            Nine("pill", panel, NightPanel, r.height / 2f, 46f);
            Words(panel, text, size, Color.white);
        }

        /// <summary>The chosen stall's card along the bottom: its icon, name, what you do, best and stars, how to start.</summary>
        void DrawChosen(float w, float time)
        {
            // bottom left: the chibi stands in the middle of the midway, under the stall
            var r = new Rect(40f, 812f, 760f, 230f);
            var colour = BoothColours[Selected];
            Card(r, colour, 62f);
            if (Selected < 6)
            {
                var m = (Machine)Selected;
                Pic(Icons[Selected], new Vector2(r.x + 112f, r.y + 128f), 150f + 6f * Mathf.Sin(time * 3f), Color.white);
                Words(new Rect(r.x + 22f, r.y + 22f, r.width - 44f, 62f), ArcadeStrings.Name(m).ToUpperInvariant(), 40, Color.white, TextAnchor.MiddleCenter, 3f);
                Paragraph(new Rect(r.x + 210f, r.y + 84f, r.width - 400f, 78f), ArcadeStrings.Hint(m), 26, Ink, TextAnchor.MiddleLeft, true);
                int best = Progress.Best[Selected];
                Words(new Rect(r.x + 210f, r.y + 150f, 420f, 40f), best >= 0 ? ArcadeStrings.Best(best) : ArcadeStrings.NoBest, 22, InkMuted,
                      TextAnchor.MiddleLeft, 0f, false);
                Stars(new Vector2(r.xMax - 120f, r.y + 120f), best >= 0 ? ArcadeProgress.Stars(m, best) : 0, 46f, 56f);
            }
            else
            {
                Pic("plush" + Mathf.Clamp(Progress.PrizesWon - 1, 0, 7), new Vector2(r.x + 112f, r.y + 132f), 140f, Color.white);
                Words(new Rect(r.x + 22f, r.y + 22f, r.width - 44f, 62f), ArcadeStrings.Prizes.ToUpperInvariant(), 40, Color.white, TextAnchor.MiddleCenter, 3f);
                Words(new Rect(r.x + 210f, r.y + 92f, r.width - 260f, 60f), ArcadeStrings.PrizesWon(Progress.PrizesWon, ArcadeProgress.Prizes), 30, Ink,
                      TextAnchor.MiddleLeft);
                Words(new Rect(r.x + 210f, r.y + 146f, r.width - 260f, 40f),
                      Progress.ToNextPrize > 0 ? ArcadeStrings.ToNextPrize(Progress.ToNextPrize) : ArcadeStrings.AllPrizes, 22, InkMuted, TextAnchor.MiddleLeft, 0f, false);
            }
            // how to start (or what's missing), under the card
            bool camera = PlayerGate.State(_input) != GateState.NoService;
            string hint = TwoPlayers
                ? !camera ? ArcadeStrings.ChooseKeys : _slots.Present < 2 ? ArcadeStrings.BothStepIn : _slots.TooClose ? ArcadeStrings.StandApart : ArcadeStrings.BothRaise
                : PlayerGate.State(_input) switch
                {
                    GateState.NoService => ArcadeStrings.ChooseKeys,
                    GateState.NoPlayer => CommonStrings.StepIn,
                    GateState.Placing => PlayerGate.PlacementHint(_input),
                    GateState.Calibrating => CommonStrings.HoldStill,
                    _ => PlayerGate.PlacementHint(_input) ?? (Selected < 6 ? ArcadeStrings.ChooseHint : ArcadeStrings.PrizesHint),
                };
            // right of the chibis (two of them, or one up at the prize counter, reach further right than one on the
            // midway), on a dark panel; above the skeleton mirror while that shows in the corner (only while the camera
            // can't follow the player): on the box the panel covered the mirror, and the second chibi (2026-11-23)
            bool hands = Selected < 6 && camera && !TwoPlayers;
            float left = Mathf.Max(w / 2f + 170f, ChibisRight(w) + 30f);
            float textWidth = Mathf.Max(320f, w - 40f - left - (hands ? 196f : 72f));
            var lines = Wrap(hint, 28, true, textWidth);
            float longest = 0f;
            foreach (var l in lines) longest = Mathf.Max(longest, SportHud.Style(28, true).CalcSize(new GUIContent(l)).x);
            float boxW = longest + (hands ? 196f : 72f), boxH = Mathf.Max(hands ? 132f : 0f, lines.Count * 28f * 1.3f + 44f);
            var hintBox = new Rect(left, r.y + r.height / 2f - boxH / 2f, boxW, boxH);
            var mirror = _mirror != null ? _mirror.CornerRect(w) : Rect.zero;
            if (mirror.width > 0f && hintBox.xMax > mirror.x - 16f && hintBox.yMax > mirror.y - 16f) hintBox.y = mirror.y - 16f - boxH;
            Nine("panel", hintBox, NightPanel, 40f, 60f);
            if (hands) Pic("hands_up", new Vector2(hintBox.x + 84f, hintBox.center.y), 112f, Color.white);
            Paragraph(new Rect(hintBox.x + (hands ? 160f : 36f), hintBox.y, textWidth, hintBox.height), hint, 28, Color.white, TextAnchor.MiddleLeft, true);
            if (TwoPlayers && camera)
                for (int p = 0; p < 2; p++)
                {
                    var s = _slots[p];
                    string state = !s.Present ? "—" : s.Ready ? "✔" : s.Calibrated ? "↑↑" : "…";
                    Words(new Rect(p == 0 ? 40f : w - 340f, 200f, 300f, 50f), $"{ArcadeStrings.Player(p)} {state}", 30, BoothView.PlayerColour(p),
                          p == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, 3f);
                }
        }

        /// <summary>How far right the chibis on the midway reach on the screen, in the HUD's pixels, seen from the shot the
        /// hall's camera is going to (their places, not where they are walking: the hint doesn't slide with them).</summary>
        float ChibisRight(float w)
        {
            var s = _shotTo;
            var forward = (s.Target - s.Position).normalized;
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            float k = 540f / Mathf.Tan(s.Fov * 0.5f * Mathf.Deg2Rad);
            float most = w / 2f;
            for (int p = 0; p < (TwoPlayers ? 2 : 1); p++)
            {
                var d = HallFeet(Selected, p) + Vector3.up * 0.8f + right * 0.42f - s.Position;
                float z = Vector3.Dot(d, forward);
                if (z > 0.1f) most = Mathf.Max(most, w / 2f + Vector3.Dot(d, right) / z * k);
            }
            return most;
        }

        // ---------------------------------------------------------------- a round

        Rect HowToRect(float w) => new Rect(w / 2f - 600f, 250f, 1200f, 520f);

        void DrawHowTo(float w)
        {
            var r = HowToRect(w);
            var colour = BoothColours[(int)Playing];
            float pop = Mathf.Clamp01(_phaseTime / 0.25f);
            r = new Rect(r.x, r.y + (1f - pop) * 60f, r.width, r.height);
            Card(r, colour, 110f);
            Words(new Rect(r.x, r.y + 22f, r.width, 110f), ArcadeStrings.Name(Playing).ToUpperInvariant(), 76, Color.white, TextAnchor.MiddleCenter, 4f);
            if (Party != null)
                Words(new Rect(r.xMax - 360f, r.y + 22f, 320f, 110f), ArcadeStrings.GameOf(Party.Round + 1), 28, new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleRight);
            Pic(HowTos[(int)Playing], new Vector2(r.x + 270f, r.y + 290f), 380f, Color.white);
            Paragraph(new Rect(r.x + 500f, r.y + 160f, r.width - 560f, 240f), ArcadeStrings.HowTo(Playing), 38, Ink);
            var track = new Rect(r.x + 90f, r.yMax - 64f, r.width - 180f, 18f);
            Nine("pill", track, new Color(0.08f, 0.1f, 0.22f, 0.12f), 9f, 46f);
            float fill = Mathf.Clamp01(_phaseTime / howToSeconds);
            Nine("pill", new Rect(track.x, track.y, Mathf.Max(track.height, track.width * fill), track.height), colour, 9f, 46f);
            string under = UsingKeys ? ArcadeStrings.KeyHelp(Playing) : RoundPlayers == 2 ? ArcadeStrings.BothRaise : CommonStrings.RaiseHands;
            // under the words, beside the picture (across the card it ran over the picture's table)
            Words(new Rect(r.x + 500f, r.yMax - 122f, r.width - 560f, 50f), under, 26, InkMuted, TextAnchor.MiddleLeft, 0f, false);
        }

        void DrawCountdown(float w)
        {
            int n = Mathf.CeilToInt(countdownSeconds - _phaseTime);
            float t = _phaseTime - Mathf.Floor(_phaseTime);
            float pop = 1f + 0.35f * Mathf.Exp(-t * 7f);
            var c = new Vector2(w / 2f, 470f);
            Pic("sunburst", c, 560f * pop, new Color(1f, 0.85f, 0.45f, 0.35f), _phaseTime * 40f);
            Pic("glow", c, 420f, new Color(1f, 0.8f, 0.4f, 0.35f));
            Words(new Rect(0f, c.y - 120f, w, 240f), n > 0 ? n.ToString() : CommonStrings.Go, 170, n > 0 ? Color.white : ArcadeFx.Sun,
                  TextAnchor.MiddleCenter, 6f, true, pop);
        }

        Rect ScoreRect(float w, int p) => p == 0 ? new Rect(30f, 26f, 390f, 120f) : new Rect(w - 420f, 26f, 390f, 120f);

        void DrawPlaying(float w)
        {
            var rules = Rules;
            if (rules == null) return;
            float time = Time.time;
            // the clock
            var clock = new Rect(w / 2f - 104f, 22f, 208f, 128f);
            Plate(clock, rules.Left <= 10f && Current == Phase.Playing, time);
            int left = Mathf.CeilToInt(rules.Left);
            Words(new Rect(clock.x, clock.y + 14f, clock.width, 74f), left.ToString(), 62, left <= 5 && Current == Phase.Playing ? ArcadeFx.Coral : Color.white);
            Words(new Rect(clock.x, clock.y + 78f, clock.width, 34f), ArcadeStrings.Time, 18, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleCenter, 0f, false);
            for (int p = 0; p < RoundPlayers; p++)
            {
                var r = ScoreRect(w, p);
                Plate(r, false, time);
                string label = RoundPlayers == 2 ? ArcadeStrings.Player(p).ToUpperInvariant() : ArcadeStrings.Points;
                var anchor = p == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                Words(new Rect(r.x + 40f, r.y + 18f, r.width - 80f, 30f), label, 20, RoundPlayers == 2 ? BoothView.PlayerColour(p) : new Color(1f, 1f, 1f, 0.65f), anchor, 0f, false);
                Words(new Rect(r.x + 40f, r.y + 40f, r.width - 80f, 66f), rules.Score[p].ToString(), 56, ArcadeFx.Sun, anchor);
                int streak = Streak(rules, p);
                if (streak >= 3) Words(new Rect(r.x + 30f, r.yMax + 4f, r.width - 60f, 44f), ArcadeStrings.Streak(streak), 30, ArcadeFx.Sun, anchor, 3f);
            }
            if (RoundPlayers == 1 && Progress.Best[(int)Playing] >= 0)
            {
                var b = new Rect(w - 360f, 26f, 330f, 80f);
                Nine("pill", b, NightPanel, 40f, 46f);
                Words(b, ArcadeStrings.Best(Progress.Best[(int)Playing]), 28, new Color(1f, 1f, 1f, 0.85f));
            }
            if (Playing == Machine.Wall) DrawComingShape(w);
            if (Current == Phase.Playing && _phaseTime < 5f || Current == Phase.Countdown)
                Pill(w / 2f, 1000f, UsingKeys ? ArcadeStrings.KeyHelp(Playing) : ArcadeStrings.Hint(Playing), Color.white, 32);
        }

        /// <summary>Muri!: the shape the coming wall wants of each player, drawn as a little figure (what to make, before
        /// the wall is close enough to read; two players: each under their score, in their colour, green while held).</summary>
        void DrawComingShape(float w)
        {
            if (!(Rules is WallRules wall) || wall.Coming == null) return;
            for (int p = 0; p < wall.Players; p++)
            {
                var box = wall.Players == 2 ? new Rect(p == 0 ? 440f : w - 590f, 22f, 150f, 170f) : new Rect(w / 2f + 130f, 22f, 150f, 170f);
                DrawShape(box, wall.Coming.Poses[p], wall.Boards[p].MatchNow >= WallRules.PassAt ? ArcadeFx.Leaf : wall.Players == 2 ? Color.Lerp(BoothView.PlayerColour(p), Color.white, 0.25f) : Cream);
            }
        }

        void DrawShape(Rect box, WallPose pose, Color colour)
        {
            Nine("plate", box, Color.white, 40f, 92f);
            float u = 34f;
            var hips = new Vector2(box.center.x + pose.Step * 18f, box.y + 112f + (pose.Squat ? 14f : 0f));
            var shoulders = hips + new Vector2(0f, -u);
            Pic("dot", shoulders + new Vector2(0f, -0.62f * u), 0.9f * u, colour);
            Limb(hips, shoulders, 0.42f * u, colour);
            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                var sh = shoulders + new Vector2(left ? -0.3f * u : 0.3f * u, 0f);
                var elbow = sh + Flip(Geo.Limb(left, left ? pose.LeftUpper : pose.RightUpper)) * 0.55f * u;
                var hand = elbow + Flip(Geo.Limb(left, left ? pose.LeftFore : pose.RightFore)) * 0.55f * u;
                Limb(sh, elbow, 0.2f * u, colour);
                Limb(elbow, hand, 0.2f * u, colour);
                var hip = hips + new Vector2(left ? -0.14f * u : 0.14f * u, 0f);
                float thigh = pose.Squat ? 55f : left ? pose.LeftThigh : pose.RightThigh;
                var knee = hip + Flip(Geo.Limb(left, pose.Legs || pose.Squat ? thigh : 4f)) * 0.5f * u;
                var foot = knee + Flip(Geo.Limb(left, pose.Squat ? 8f : pose.Legs ? thigh : 2f)) * 0.5f * u;
                Limb(hip, knee, 0.22f * u, colour);
                Limb(knee, foot, 0.22f * u, colour);
            }
        }

        static Vector2 Flip(Vector2 v) => new Vector2(v.x, -v.y);

        void Limb(Vector2 a, Vector2 b, float width, Color colour)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            var mid = (a + b) / 2f;
            Pic("pill", new Rect(mid.x - (len + width) / 2f, mid.y - width / 2f, len + width, width), colour, angle);
        }

        static int Streak(MachineRules rules, int p) => rules switch
        {
            WhackRules r => r.Boards[p].Combo,
            SliceRules r => r.Boards[p].Streak,
            WallRules r => r.Boards[p].Streak,
            CatchRules r => r.Boards[p].Combo,
            HoopRules r => r.Boards[p].Streak,
            _ => 0,
        };

        void DrawPopups()
        {
            foreach (var p in _fx.Popups)
            {
                if (!ToGui(p.At, out var at)) continue;
                float k = p.Age / p.Life;
                float pop = 1f + 0.4f * Mathf.Exp(-p.Age * 10f);
                var c = p.Colour;
                c.a = Mathf.Clamp01((1f - k) / 0.3f);
                // kept on the screen, under the score plates (Godit!'s close camera carried a rising "x2" off its top)
                at.y = Mathf.Max(at.y, 190f + p.Size * 0.5f);
                Words(new Rect(at.x - 200f, at.y - p.Size, 400f, p.Size * 2f), p.Text, Mathf.RoundToInt(p.Size), c, TextAnchor.MiddleCenter, 3.5f, true, pop);
            }
        }

        void DrawBanner(float w)
        {
            float t = Time.time - _bannerAt;
            if (t > 1.8f || string.IsNullOrEmpty(_banner)) return;
            float slide = t < 0.2f ? 1f - t / 0.2f : t > 1.5f ? (t - 1.5f) / 0.3f : 0f;
            float y = 360f;
            var r = new Rect(w / 2f - 440f + slide * (t < 0.2f ? -w : w), y, 880f, 220f);
            Pic("ribbon", r, _bannerColour);
            Words(new Rect(r.x, r.y + 40f, r.width, 120f), _banner, 70, Color.white, TextAnchor.MiddleCenter, 4f);
            if (!string.IsNullOrEmpty(_bannerSub)) Words(new Rect(r.x, r.yMax + 2f, r.width, 50f), _bannerSub, 30, Color.white, TextAnchor.MiddleCenter, 3f);
        }

        // ---------------------------------------------------------------- results

        Rect ResultsRect(float w) => new Rect(w / 2f - 560f, 170f, 1120f, 640f);

        void DrawResults(float w)
        {
            var r = ResultsRect(w);
            float pop = Mathf.Clamp01(_phaseTime / 0.3f);
            r = new Rect(r.x, r.y + (1f - pop) * 80f, r.width, r.height);
            Card(r, BoothColours[(int)Playing], 100f);
            Words(new Rect(r.x, r.y + 22f, r.width, 100f), ArcadeStrings.Name(Playing).ToUpperInvariant(), 60, Color.white, TextAnchor.MiddleCenter, 3f);
            if (RoundPlayers == 1)
                Words(new Rect(r.x, r.y + 140f, r.width, 110f), LastScores[0].ToString(), 100, Ink);
            else
                for (int p = 0; p < 2; p++)
                {
                    var c = new Rect(r.x + (p == 0 ? 60f : r.width / 2f), r.y + 140f, r.width / 2f - 60f, 110f);
                    Words(c, $"{ArcadeStrings.Player(p)}: {LastScores[p]}", 50, LastRoundWinner == p ? BoothView.PlayerColour(p) : Ink);
                }
            Words(new Rect(r.x, r.y + 245f, r.width, 40f), ArcadeStrings.Points, 24, InkMuted, TextAnchor.MiddleCenter, 0f, false);
            Stars(new Vector2(r.center.x, r.y + 345f), LastReward.Stars, 96f, 140f, (_phaseTime - 0.35f) / 0.25f);
            Pic("ticket", new Vector2(r.center.x - 230f, r.y + 470f), 110f, Color.white, -6f);
            Words(new Rect(r.center.x - 160f, r.y + 440f, 480f, 60f),
                  $"{ArcadeStrings.TicketsWon(LastReward.Tickets)}  ·  {ArcadeStrings.TicketsInAll(Progress.Tickets)}", 32, Ink, TextAnchor.MiddleLeft);
            if (LastReward.NewBest && _phaseTime > 0.8f)
            {
                var rib = new Rect(r.center.x - 240f, r.y + 505f, 480f, 120f);
                Pic("ribbon", rib, ArcadeFx.Coral);
                Words(new Rect(rib.x, rib.y + 16f, rib.width, 76f), CommonStrings.NewBest, 34, Color.white, TextAnchor.MiddleCenter, 3f);
            }
            else if (RoundPlayers == 2 || Party != null)
                Words(new Rect(r.x, r.y + 530f, r.width, 50f),
                      LastRoundWinner >= 0 ? ArcadeStrings.RoundWinner(LastRoundWinner) : RoundPlayers == 2 ? ArcadeStrings.Draw : ArcadeStrings.GameOf(Party.Round),
                      36, LastRoundWinner >= 0 ? BoothView.PlayerColour(LastRoundWinner) : Ink);
            if (_prizeShown >= 0 && _phaseTime > 1.2f)
            {
                float k = Mathf.Clamp01((_phaseTime - 1.2f) / 0.3f);
                var at = new Vector2(r.xMax + 150f, r.y + 300f);
                Pic("sunburst", at, 360f * k, new Color(1f, 0.85f, 0.45f, 0.35f), Time.time * 30f);
                Pic("plush" + _prizeShown, at, 210f * Mathf.Max(0.05f, k), Color.white, Mathf.Sin(Time.time * 3f) * 6f);
                Words(new Rect(at.x - 190f, at.y + 110f, 380f, 80f), ArcadeStrings.WonPrize(_prizeShown), 28, ArcadeFx.Sun, TextAnchor.MiddleCenter, 3f);
            }
            string next = Party != null
                ? Party.Over ? ArcadeStrings.GameOf(ArcadeParty.Rounds) : ArcadeStrings.NextGame(Party.Current)
                : UsingKeys ? ArcadeStrings.AgainKeys : PlayerGate.PlacementHint(_input) ?? ArcadeStrings.AgainOrBack;
            if (_phaseTime > 1.5f) Hint(new Rect(w / 2f - 700f, r.yMax + 22f, 1400f, 62f), next, 30);
        }

        void DrawPartyEnd(float w)
        {
            var r = new Rect(w / 2f - 600f, 190f, 1200f, 600f);
            Card(r, ArcadeFx.Grape, 100f);
            Words(new Rect(r.x, r.y + 22f, r.width, 100f), ArcadeStrings.Party, 56, Color.white, TextAnchor.MiddleCenter, 3f);
            if (Party.Players == 1)
            {
                Words(new Rect(r.x, r.y + 135f, r.width, 120f), Party.Total[0].ToString(), 104, Ink);
                Words(new Rect(r.x, r.y + 250f, r.width, 50f), ArcadeStrings.PartyTotal(Party.Total[0]), 30, InkMuted, TextAnchor.MiddleCenter, 0f, false);
            }
            else
            {
                int winner = Party.Winner;
                Words(new Rect(r.x, r.y + 135f, r.width, 100f), winner >= 0 ? ArcadeStrings.PartyWinner(winner) : ArcadeStrings.Draw, 54,
                      winner >= 0 ? BoothView.PlayerColour(winner) : Ink);
                for (int p = 0; p < 2; p++)
                    Words(new Rect(r.x + (p == 0 ? 80f : r.width / 2f), r.y + 235f, r.width / 2f - 80f, 100f),
                          $"{ArcadeStrings.Player(p)}: {ArcadeStrings.Wins(Party.Wins[p])} · {Party.Total[p]}", 32, BoothView.PlayerColour(p));
            }
            for (int i = 0; i < Party.Scores.Count && i < Party.Order.Length; i++)
            {
                var at = new Vector2(r.x + 180f + i * (r.width - 360f) / (ArcadeParty.Rounds - 1), r.y + 420f);
                Pic(Icons[(int)Party.Order[i]], at, 110f, Color.white);
                var sc = Party.Scores[i];
                bool two = Party.Players == 2;
                Words(new Rect(at.x - 130f, at.y + 56f, 260f, 46f), two ? $"{sc[0]} : {sc[1]}" : sc[0].ToString(), 30,
                      !two || sc[0] == sc[1] ? Ink : BoothView.PlayerColour(sc[0] > sc[1] ? 0 : 1));
            }
            if (_phaseTime > 2f) Hint(new Rect(w / 2f - 700f, r.yMax + 22f, 1400f, 62f), UsingKeys ? ArcadeStrings.AgainKeys : ArcadeStrings.AgainOrBack, 30);
        }
    }
}
