using UnityEngine;

namespace MoveIt.Games.Volley
{
    /// <summary>
    /// Volejboll!'s screen (the pictures: tools/volley/hud.py): two score tiles while they play, a small white person who shows a move until one has made it, the faces of who plays,
    /// a word when a ball is out. Everything in one <see cref="HudBatch"/> draw, in units of a 1080 screen.
    /// </summary>
    public sealed class VolleyHud
    {
        readonly HudBatch _batch;
        public float W { get; private set; } = 1920f;
        VolleyPicture _word;
        float _wordAge = 99f, _wordFor, _fade, _fadeRate, _time;
        readonly float[] _popped = { 99f, 99f };
        static readonly Color Ink = new Color(0.141f, 0.212f, 0.361f);

        public VolleyHud(Texture sheet) { _batch = new HudBatch(sheet, sheet); }
        public void Dispose() => _batch.Dispose();

        // ---- what happens

        public void Word(VolleyWord word, float seconds, float after = 0f) { _word = word.Now; _wordAge = -after; _wordFor = seconds; }
        public void NoWord() => _wordAge = 99f;
        public bool WordShows => _wordAge < _wordFor;
        public void Scored(int team) => _popped[team] = 0f;
        /// <summary>White for a moment: a cut between two pictures.</summary>
        public void Fade(float seconds) { _fade = 1f; _fadeRate = 1f / Mathf.Max(0.05f, seconds); }
        public void Step(float dt)
        {
            _time += dt;
            _wordAge += dt;
            _popped[0] += dt; _popped[1] += dt;
            _fade = Mathf.Max(0f, _fade - dt * _fadeRate);
        }

        // ---- drawn (inside OnGUI's repaint)

        public void Begin(float width) { W = width; _batch.Clear(); }
        public void Draw(Matrix4x4 gui)
        {
            if (_fade > 0.004f) Fill(new Rect(0f, 0f, W, 1080f), White(_fade));
            _batch.Draw(gui);
        }

        static Color White(float a) => new Color(1f, 1f, 1f, a);
        static Color With(Color c, float a) { c.a = a; return c; }
        public static float Pop(float t) => t < 0f ? 0f : 1f + 0.8f * Mathf.Exp(-t * 13f) - 0.12f * Mathf.Exp(-t * 7f) * Mathf.Sin(t * 26f);
        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        /// <summary>From nothing to its size, a little past it.</summary>
        static float Come(float t) => t <= 0f ? 0f : 1f - Mathf.Exp(-t * 11f) * Mathf.Cos(t * 15f);

        void Mid(in VolleyPicture p, float x, float y, float size, float alpha = 1f, float degrees = 0f) => Mid(p, x, y, size, White(alpha), degrees);
        void Mid(in VolleyPicture p, float x, float y, float size, Color tint, float degrees = 0f) =>
            _batch.Image(new Rect(x - p.W * size * 0.5f, y - p.H * size * 0.5f, p.W * size, p.H * size), p.Uv, tint, degrees);
        void Left(in VolleyPicture p, float x, float y, float size, Color tint) => _batch.Image(new Rect(x, y - p.H * size * 0.5f, p.W * size, p.H * size), p.Uv, tint);
        void Fill(Rect r, Color c)
        {
            var u = VolleySheet.White.Uv;
            _batch.Image(r, new Rect(u.center.x, u.center.y, 0f, 0f), c);
        }
        void Nine(in VolleyPicture p, Rect r, float border, Color tint) =>
            _batch.Nine(r, border, p.Uv, new Vector2(p.Uv.width * border / p.W, p.Uv.height * border / p.H), tint, fromSheet: true);
        void Panel(Rect r, float alpha) => Nine(VolleySheet.Panel, r, 44f, White(alpha));
        void Pill(Rect r, Color c) => Nine(VolleySheet.Pill, r, Mathf.Min(38f, r.height * 0.49f), c);

        void Number(int n, float x, float y, float size, Color tint)
        {
            string s = Mathf.Max(0, n).ToString();
            float wide = 0f;
            foreach (char c in s) wide += VolleySheet.Digits[c - '0'].W * size;
            float at = x - wide * 0.5f;
            foreach (char c in s)
            {
                var p = VolleySheet.Digits[c - '0'];
                Mid(p, at + p.W * size * 0.5f, y, size, tint);
                at += p.W * size;
            }
        }

        // ---- the match

        /// <summary>Between the two halves.</summary>
        public void Divide() => Fill(new Rect(W * 0.5f - 5f, 0f, 10f, 1080f), Color.white);

        /// <summary>The score: a tile a team in its colour, the ball beside who serves.</summary>
        public void Score(int a, int b, Color ca, Color cb, int server, float show)
        {
            if (show <= 0.01f) return;
            float y = 82f - (1f - Ease(show)) * 180f, x = W * 0.5f;
            const float half = 70f;
            Mid(VolleySheet.Tile, x - half, y, 1f, ca);
            Mid(VolleySheet.Tile, x + half, y, 1f, cb);
            Number(a, x - half, y - 3f, Pop(_popped[0]), Color.white);
            Number(b, x + half, y - 3f, Pop(_popped[1]), Color.white);
            if (server >= 0) Mid(VolleySheet.Ball, x + (server == 0 ? -1f : 1f) * (half + 104f), y - 2f, 0.86f);
        }

        /// <summary>A word that has popped up, in the upper middle.</summary>
        public void Words(float y = 262f)
        {
            if (_wordAge < 0f || _wordAge >= _wordFor) return;
            float gone = Ease((_wordFor - _wordAge) / 0.14f);
            Mid(_word, W * 0.5f, y, Mathf.Min(1f, (W - 200f) / _word.W) * Come(_wordAge) * Mathf.Lerp(0.8f, 1f, gone), gone);
        }

        public static VolleyPicture Picture(Move move) => move switch { Move.Bump => VolleySheet.Low, Move.Set => VolleySheet.Up, _ => VolleySheet.Swing };

        /// <summary>The move this ball wants, in the player's half of the screen, while they are still learning it.</summary>
        public void Hint(Move move, float x, float age, bool made)
        {
            var p = Picture(move);
            float nod = move == Move.Hit ? 5f * Mathf.Sin(_time * 7f) : 0f;
            Mid(p, x, 930f + (move == Move.Bump ? 7f : -7f) * Mathf.Abs(Mathf.Sin(_time * 4.2f)), Come(age) * 0.82f, 1f, nod);
            if (made) Mid(VolleySheet.Tick, x + 104f, 806f, Come(age));
        }

        /// <summary>Their hitter goes up: both hands up at the net, or low? The one the camera sees is the bigger one.</summary>
        public void Choice(float x, float age, Defence shown)
        {
            float k = Come(age);
            void One(in VolleyPicture p, float at, bool on) => Mid(p, at, on ? 890f : 908f, k * (on ? 1.02f : 0.74f), on || shown == Defence.None ? 1f : 0.55f);
            One(VolleySheet.Up, x - 118f, shown == Defence.Block);
            One(VolleySheet.Low, x + 118f, shown == Defence.Receive);
        }

        /// <summary>A smash is coming (easy only): over their hitter.</summary>
        public void Bang(Vector2 at, float age) => Mid(VolleySheet.Bang, at.x, at.y, Come(age) * (1f + 0.06f * Mathf.Sin(_time * 18f)));

        /// <summary>Somebody has to come back before the camera.</summary>
        public void StepIn(float x, float y = 560f, float size = 1.1f, bool veil = true, float wide = 0f)
        {
            if (veil) Fill(wide > 0f ? new Rect(x - wide * 0.5f, 0f, wide, 1080f) : new Rect(0f, 0f, W, 1080f), new Color(1f, 1f, 1f, 0.45f));
            Mid(VolleySheet.StepIn, x, y, size * (1f + 0.03f * Mathf.Sin(_time * 4f)));
        }

        /// <summary>A line of text on a white pill (what the camera needs changed: rare).</summary>
        public void Say(string text, float x, float y)
        {
            float w = Mathf.Min(W - 80f, 90f + text.Length * 17.5f);
            Pill(new Rect(x - w * 0.5f, y - 40f, w, 80f), White(0.95f));
            _batch.Text(GUI.skin.font, new Rect(x - w * 0.5f, y - 40f, w, 78f), text, 34, FontStyle.Bold, Ink, TextAnchor.MiddleCenter);
        }

        // ---- before and after

        /// <summary>Both hands up starts (or OK). <paramref name="ready"/>: this one has them up; a count while the other one is waited for.</summary>
        public void Start(float x, bool there, bool ready, Color colour, int count, bool ok)
        {
            const float y = 868f;
            if (!there) Mid(ok ? VolleySheet.StepIn : VolleySheet.Stand, x, y, 0.9f, With(colour, ok ? 1f : 0.55f));
            else
            {
                float beat = ready ? 1.05f : 1f + 0.035f * Mathf.Sin(_time * 5f);
                Mid(VolleySheet.Ready, x, y, beat, colour);
                if (ready) Mid(VolleySheet.Tick, x + 96f, y - 108f, 1.1f);
            }
            if (count > 0) { Mid(VolleySheet.Ring, x, y, 0.62f, Ink); Number(count, x, y, 0.8f, Color.white); }
            if (ok) Mid(VolleySheet.Ok, x + (there ? 140f : 176f), y + 92f, 1f);
        }

        /// <summary>The name and the three choices, on the left; the match goes on at their right.</summary>
        public void Title(VolleyMenu menu, bool camera, int cups, float age)
        {
            float x = 430f;
            var t = VolleySheet.Title;
            Mid(t, x, 190f, Come(age) * 0.86f, 1f, -2f);
            float top = 372f, h = 118f;
            for (int i = 0; i < VolleyMenu.Rows; i++)
            {
                bool on = (int)menu.Selected == i, off = i == 1 && menu.Mode == VolleyMode.Versus;
                float y = top + i * (h + 18f) + h * 0.5f, w = on ? 640f : 580f, k = Ease((age - 0.12f - 0.05f * i) / 0.25f);
                if (k <= 0f) continue;
                float cx = x - (1f - k) * 700f;
                Pill(new Rect(cx - w * 0.5f, y - h * 0.5f, w, h), White(on ? 1f : 0.93f));
                float a = off ? 0.35f : 1f;
                var (icon, word) = i switch
                {
                    0 => menu.Mode switch
                    {
                        VolleyMode.Versus => (VolleySheet.IconVersus, VolleySheet.WordVersus),
                        VolleyMode.Together => (VolleySheet.IconTogether, VolleySheet.WordTogether),
                        _ => (VolleySheet.IconOne, VolleySheet.WordOne),
                    },
                    1 => menu.FormatFor(menu.Mode) == VolleyFormat.Tournament ? (VolleySheet.IconCup, VolleySheet.WordCup) : (VolleySheet.IconBall, VolleySheet.WordMatch),
                    _ => menu.Difficulty switch
                    {
                        VolleyDifficulty.Easy => (VolleySheet.IconLevel1, VolleySheet.WordEasy),
                        VolleyDifficulty.Medium => (VolleySheet.IconLevel2, VolleySheet.WordMedium),
                        _ => (VolleySheet.IconLevel3, VolleySheet.WordHard),
                    },
                };
                Mid(icon, cx - 168f, y, 1f, a);
                Left(word.Now, cx - 76f, y + 2f, 1.06f, White(a));
                if (i == 1 && cups > 0 && menu.FormatFor(menu.Mode) == VolleyFormat.Tournament) { Number(cups, cx + 206f, y, 0.62f, Ink); }
                if (on)
                {
                    float d = 4f * Mathf.Sin(_time * 5f);
                    var c = VolleySheet.Chevron;
                    bool can = i != 0 || camera;
                    _batch.Image(new Rect(cx - 280f - d + c.W * 0.5f, y - c.H * 0.5f, -c.W, c.H), c.Uv, White(can ? a : 0.25f));
                    Mid(c, cx + 280f + d, y, 1f, can ? a : 0.25f);
                }
            }
        }

        /// <summary>Who plays whom: a strip a side, the faces on them.</summary>
        public void Versus(VolleyPicture[] ours, VolleyPicture[] theirs, VolleyPicture? names, Color ca, Color cb, VolleyWord? round, float age, float left)
        {
            float k = Ease(age / 0.30f) * Ease(left / 0.25f);
            if (k <= 0f) return;
            // (two halves: each pair is there itself, large)
            if (!names.HasValue) { Mid(VolleySheet.Vs, W * 0.5f, 540f, Come(age - 0.22f) * Mathf.Min(1f, k * 1.2f) * 1.25f); return; }
            const float y = 872f, h = 138f;
            float mid = W * 0.5f, w = mid + 70f, off = (1f - k) * (mid + 260f);
            Pill(new Rect(-70f - off, y - h * 0.5f, w, h), ca);
            Pill(new Rect(mid + off, y - h * 0.5f, w, h), cb);
            for (int i = 0; i < 2; i++)
            {
                Mid(ours[i], mid - 330f + i * 158f - off, y - 26f, 1.26f);
                Mid(theirs[i], mid + 172f + i * 158f + off, y - 26f, 1.26f);
            }
            Left(names.Value, mid + 420f + off, y, Mathf.Min(1.1f, (mid - 470f) / names.Value.W), Color.white);
            Mid(VolleySheet.Vs, mid, y, Come(age - 0.22f) * Mathf.Min(1f, k * 1.2f));
            if (round.HasValue)
            {
                var r = round.Value.Now;
                float rw = r.W + 110f;
                Pill(new Rect(mid - rw * 0.5f, 60f - (1f - k) * 200f, rw, 104f), White(1f));
                Mid(r, mid, 113f - (1f - k) * 200f, 1f);
            }
        }

        static VolleyPicture[] FacesOf(int team, VolleyPicture[] you) =>
            team == VolleyTournament.You ? you : new[] { VolleySheet.Faces[2 * team], VolleySheet.Faces[2 * team + 1] };

        /// <summary>The tournament: eight pairs from the left, whoever wins goes on to the right, the cup at the end.</summary>
        public void Bracket(VolleyTournament t, VolleyPicture[] you, Color colour, float age)
        {
            float k = Ease(age / 0.3f);
            float cardW = 1180f, cardH = 940f, x0 = W * 0.5f - 690f, y0 = 70f + (1f - k) * 60f;
            Panel(new Rect(x0, y0, cardW, cardH), k);
            float[] cx = { x0 + 140f, x0 + 440f, x0 + 720f, x0 + 1030f };
            float Y(int round, int i) { float step = (cardH - 90f) / 8f * (1 << round); return y0 + 45f + step * (i + 0.5f); }
            var line = new Color(0.80f, 0.85f, 0.92f, k);
            void Pair(int team, float x, float y, float size, bool alive, bool shows)
            {
                if (!shows) { Mid(VolleySheet.Ring, x, y, 0.42f * size, new Color(0.88f, 0.91f, 0.95f, k)); return; }
                if (team == VolleyTournament.You) Pill(new Rect(x - 104f * size, y - 47f * size, 208f * size, 94f * size), With(colour, k * (alive ? 1f : 0.35f)));
                var f = FacesOf(team, you);
                float a = k * (alive ? 1f : 0.30f);
                Mid(f[0], x - 46f * size, y, 0.60f * size, a);
                Mid(f[1], x + 46f * size, y, 0.60f * size, a);
            }
            for (int r = 0; r < VolleyTournament.Rounds; r++)
            {
                var results = t.Results[r];
                for (int i = 0; i < results.Length; i++)
                {
                    var m = results[i];
                    float ya = Y(r, 2 * i), yb = Y(r, 2 * i + 1), xe = cx[r] + 112f, end = cx[r + 1] - (r == 2 ? 112f : 116f), xj = (xe + end) * 0.5f, ym = (ya + yb) * 0.5f;
                    Fill(new Rect(xe, ya - 3f, xj - xe, 6f), line); Fill(new Rect(xe, yb - 3f, xj - xe, 6f), line);
                    Fill(new Rect(xj - 3f, ya - 3f, 6f, yb - ya + 6f), line); Fill(new Rect(xj, ym - 3f, end - xj, 6f), line);
                    bool known = r == 0 || t.Results[r - 1][2 * i].Played, knownB = r == 0 || t.Results[r - 1][2 * i + 1].Played;
                    Pair(m.A, cx[r], ya, 0.98f, !m.Played || m.Winner == m.A, known);
                    Pair(m.B, cx[r], yb, 0.98f, !m.Played || m.Winner == m.B, knownB);
                }
            }
            float yc = Y(2, 0) * 0.5f + Y(2, 1) * 0.5f;
            Mid(VolleySheet.BigCup, cx[3], yc, k);
        }

        /// <summary>It's decided: the score where it was all the time (or the cup in its place), the word under it.</summary>
        public void Result(VolleyWord word, int a, int b, Color ca, Color cb, bool cup, float age)
        {
            var w = word.Now;
            float x = W * 0.5f, y = 256f;
            if (cup) Mid(VolleySheet.BigCup, x, 98f, Come(age - 0.25f) * 0.86f, 1f, 3f * Mathf.Sin(_time * 2.2f));
            else Score(a, b, ca, cb, -1, 1f);
            Mid(w, x, y, Come(age) * Mathf.Min(1f, (W - 300f) / w.W));
        }
    }
}
