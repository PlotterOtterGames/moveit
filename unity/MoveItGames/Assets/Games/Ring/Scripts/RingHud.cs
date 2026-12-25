using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// Boks!'s screen (2026-12-25; the pictures: tools/boks/hud.py): while they box only who has how much left, the clock and the round, one
    /// word when something is decided; everywhere else faces, stars and belts, and a small white person where somebody has to do something.
    /// Everything in one <see cref="HudBatch"/> draw, in units of a 1080 screen.
    /// </summary>
    public sealed class RingHud
    {
        readonly HudBatch _batch;
        float _w = 1920f;

        RingPicture _word;
        float _wordAge = 99f, _wordFor;
        bool _counts;
        /// <summary>A word shows (tests).</summary>
        public bool WordShows => _wordAge >= 0f && _wordAge < _wordFor;

        readonly float[] _left = { 1f, 1f }, _lost = { 1f, 1f }, _holds = new float[2], _knock = new float[2];
        static readonly Color Ink = new Color(0.20f, 0.14f, 0.27f), Red = Hex("#F2443A"), Blue = Hex("#2A78EA"), Cream = Hex("#FFF8EC"), Pale = Hex("#D6C8BE");

        static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;

        public RingHud(Texture sheet) { _batch = new HudBatch(sheet, sheet); }
        public void Dispose() => _batch.Dispose();

        public void Clear()
        {
            _wordAge = 99f;
            for (int i = 0; i < 2; i++) { _left[i] = _lost[i] = 1f; _holds[i] = _knock[i] = 0f; }
        }

        // ---- what happens

        public void Say(RingPicture word, float seconds, float after = 0f, bool counts = false)
        {
            _word = word;
            _wordAge = -after;
            _wordFor = seconds;
            _counts = counts;
        }

        public void Hit(int fighter) { _holds[fighter] = 0.5f; _knock[fighter] = 1f; }

        public void Step(float dt, RingFight fight)
        {
            _wordAge += dt;
            for (int i = 0; i < 2; i++)
            {
                float h = Mathf.Clamp01(fight.Fighters[i].Health);
                // what a hit took stays white for a moment, then runs down; getting up fills it again
                _left[i] = h > _left[i] ? Mathf.MoveTowards(_left[i], h, dt * 1.1f) : h;
                _holds[i] = Mathf.Max(0f, _holds[i] - dt);
                if (_lost[i] < _left[i]) _lost[i] = _left[i];
                else if (_holds[i] <= 0f) _lost[i] = Mathf.MoveTowards(_lost[i], _left[i], dt * 0.9f);
                _knock[i] = Mathf.Max(0f, _knock[i] - dt * 5f);
            }
        }

        // ---- drawn (inside OnGUI's repaint)

        public void Begin(float width)
        {
            _w = width;
            _batch.Clear();
        }

        /// <summary>The batch's only draw, with IMGUI's matrix (screen pixels a unit).</summary>
        public void Draw(Matrix4x4 gui) => _batch.Draw(gui);

        static Color White(float a) => new Color(1f, 1f, 1f, a);
        static Color With(Color c, float a) { c.a *= a; return c; }

        void Put(in RingPicture p, float x, float y, float size, Color tint) => _batch.Image(new Rect(x, y, p.W * size, p.H * size), p.Uv, tint);
        /// <summary>Round its middle.</summary>
        void Mid(in RingPicture p, float x, float y, float size, Color tint, float degrees = 0f, bool turned = false) =>
            _batch.Image(new Rect(x - (turned ? -0.5f : 0.5f) * p.W * size, y - p.H * size * 0.5f, (turned ? -1f : 1f) * p.W * size, p.H * size), p.Uv, tint, degrees);
        void Fill(Rect r, Color c)
        {
            var u = RingSheet.White.Uv;  // (its very middle: nothing of its neighbours)
            _batch.Image(r, new Rect(u.center.x, u.center.y, 0f, 0f), c);
        }

        void Pill(Rect r, Color c)
        {
            if (r.width < 1f) return;
            var p = RingSheet.Pill;
            float b = Mathf.Min(r.height, r.width) * 0.5f;
            _batch.Nine(r, b, p.Uv, new Vector2(p.Uv.width * 22f / p.W, p.Uv.height * 22f / p.H), c, fromSheet: true);
        }

        void Panel(Rect r, float a)
        {
            var p = RingSheet.Panel;
            _batch.Nine(r, 34f, p.Uv, new Vector2(p.Uv.width * 34f / p.W, p.Uv.height * 34f / p.H), White(a), fromSheet: true);
        }

        /// <summary>The whole screen in one colour: a cut between two pictures.</summary>
        public void Flash(float a)
        {
            if (a > 0.004f) Fill(new Rect(0f, 0f, _w, 1080f), White(a));
        }

        /// <summary>The line between two people's halves.</summary>
        public void Divide() => Fill(new Rect(_w * 0.5f - 3f, 0f, 6f, 1080f), Color.white);

        /// <summary>A face on a round card in its boxer's colour.</summary>
        void Face(in RingPicture face, float x, float y, float size, Color c, float a = 1f)
        {
            Mid(RingSheet.Badge, x, y, size, White(a));
            Mid(RingSheet.Badge, x, y, size * 0.9f, With(Color.Lerp(c, Color.white, 0.5f), a));
            Mid(face, x, y - 2f * size, size * 0.88f, White(a));
        }

        static Color Of(int opponent) => RingLooks.Bar(RingRoster.Opponents[opponent].Name);
        static RingPicture FaceOf(int i, int opponent) => i == 0 ? RingSheet.FaceYou : opponent < 0 ? RingSheet.FaceYou2 : RingSheet.Faces[opponent];
        static Color ColourOf(int i, int opponent) => i == 0 ? Red : opponent < 0 ? Blue : Of(opponent);

        // ---- the bout

        /// <summary><paramref name="opponent"/> under 0: two people.</summary>
        public void Bout(RingFight fight, int opponent, float alpha)
        {
            if (alpha > 0.01f)
            {
                float y = 62f - (1f - alpha) * 160f, mid = _w * 0.5f, long_ = Mathf.Min(700f, mid - 260f);
                for (int i = 0; i < 2; i++)
                {
                    float s = i == 0 ? -1f : 1f, shake = _knock[i] * 6f * Mathf.Sin(Time.unscaledTime * 70f);
                    float x0 = i == 0 ? mid - 120f - long_ : mid + 120f, yy = y + shake;
                    Pill(new Rect(x0 - 6f, yy - 25f, long_ + 12f, 50f), White(alpha));
                    Pill(new Rect(x0, yy - 19f, long_, 38f), With(Ink, alpha));
                    void Share(float of, Color c)
                    {
                        float w = of <= 0.002f ? 0f : Mathf.Max(38f, long_ * of);
                        Pill(new Rect(i == 0 ? x0 + long_ - w : x0, yy - 19f, w, 38f), c);
                    }
                    if (_lost[i] > _left[i] + 0.004f) Share(_lost[i], With(Cream, alpha));
                    Share(_left[i], With(ColourOf(i, opponent), alpha));
                    Face(FaceOf(i, opponent), mid + s * (120f + long_ + 48f), yy + 16f, 1f, ColourOf(i, opponent), alpha);
                }
                if (opponent >= 0)
                {
                    var n = RingSheet.Names[opponent];
                    Put(n, mid + 120f + long_ - 32f - n.W, y + 30f, 1f, White(alpha));
                }
                Clock(fight, mid, y + 8f, alpha);
            }
        }

        void Clock(RingFight fight, float x, float y, float alpha)
        {
            Mid(RingSheet.Clock, x, y, 1f, White(alpha));
            int left = Mathf.Max(0, Mathf.CeilToInt(RingRules.RoundSeconds - fight.RoundClock));
            // the last ten seconds, a second a beat, in red
            bool last = left <= 10 && left > 0 && fight.Phase == FightPhase.Boxing;
            var c = last ? Color.Lerp(Color.white, new Color(3.2f, 0.9f, 0.8f), 1f) : Color.white;
            c.a = alpha;
            float size = last ? 1f + 0.12f * (1f - Mathf.Repeat(fight.RoundClock, 1f)) : 1f;
            Number(new[] { left / 60, -1, left % 60 / 10, left % 10 }, x, y - 16f, size, c);
            for (int r = 0; r < RingRules.Rounds; r++) Mid(RingSheet.Pip, x + (r - 1) * 26f, y + 32f, 0.77f, With(r < fight.Round ? Red : Pale, alpha));
        }

        /// <summary>Digits round a middle; -1 = a colon.</summary>
        void Number(int[] digits, float x, float y, float size, Color c)
        {
            float w = -6f;
            foreach (int d in digits) w += (d < 0 ? RingSheet.Colon : RingSheet.Digits[d]).W + 6f;
            float at = x - w * size * 0.5f;
            foreach (int d in digits)
            {
                var p = d < 0 ? RingSheet.Colon : RingSheet.Digits[d];
                Mid(p, at + p.W * size * 0.5f, y, size, c);
                at += (p.W + 6f) * size;
            }
        }

        /// <summary>The word: it jumps out, stands, and is gone.</summary>
        public void Word()
        {
            if (!WordShows) return;
            float t = _wordAge, left = _wordFor - _wordAge;
            float pop = 1f + 0.75f * Mathf.Exp(-t * 14f) * Mathf.Cos(t * 26f), out_ = Mathf.Clamp01(left / 0.14f);
            float size = (_counts ? 1.25f : 1.15f) * pop * Mathf.Lerp(0.7f, 1f, out_);
            Mid(_word, _w * 0.5f, _counts ? 330f : 360f, size, White(Mathf.Clamp01(t / 0.05f) * out_));
        }

        /// <summary>What one can do now, shown by the small person at the side: ready, and the move, by turns.</summary>
        public void Teach(RingLessons.Move move, float alpha, float t)
        {
            if (move == RingLessons.Move.None || alpha <= 0.01f) return;
            bool does = Mathf.Repeat(t, 1.15f) > 0.5f;
            var p = !does ? (move == RingLessons.Move.Guard ? RingSheet.MoveStand : RingSheet.MoveGuard) : move switch
            {
                RingLessons.Move.Guard => RingSheet.MoveGuard, RingLessons.Move.Lean => RingSheet.MoveLean, RingLessons.Move.Hook => RingSheet.MoveHook,
                RingLessons.Move.Body => RingSheet.MoveBody, RingLessons.Move.Upper => RingSheet.MoveUpper, _ => RingSheet.MoveJab,
            };
            // (its feet stay where they are)
            float s = 1.05f, foot = 1030f + (1f - alpha) * 330f;
            _batch.Image(new Rect(230f - p.W * s * 0.5f, foot - p.H * s, p.W * s, p.H * s), p.Uv, White(alpha));
        }

        /// <summary>Nobody there (in this half, 0 or 1; -1 = one person's whole screen): the small person steps in between two arrows.</summary>
        public void StepIn(int half, float alpha)
        {
            if (alpha <= 0.01f) return;
            float x = half < 0 ? _w * 0.5f : _w * (half == 0 ? 0.25f : 0.75f), beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
            Panel(new Rect(x - 260f, 380f, 520f, 330f), alpha * 0.96f);
            Mid(RingSheet.StepIn, x, 542f, 1.08f + 0.04f * beat, White(alpha));
        }

        // ---- the pictures round it

        /// <summary>When a boss's belt comes down, seconds into the picture before the bout.</summary>
        public const float BeltAt = 0.35f;

        /// <summary>Before a bout: who it is.</summary>
        public void Versus(int opponent, float t, float left)
        {
            float a = Mathf.Clamp01(left / 0.2f), slide = Mathf.Exp(-t * 8f);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f, x = _w * 0.5f + s * (560f + slide * 900f), y = 850f;
                var c = ColourOf(i, opponent);
                if (i == 0 || opponent < 0) { Face(FaceOf(i, opponent), x, y, 1.6f, c, a); continue; }
                Pill(new Rect(x - 246f, y - 62f, 492f, 124f), White(a));
                Pill(new Rect(x - 236f, y - 52f, 472f, 104f), With(c, a));
                Face(FaceOf(i, opponent), x + 180f, y, 1.42f, c, a);
                Mid(RingSheet.Names[opponent], x - 60f, y, 1.5f, White(a));
            }
            // a boss: what it is about comes down between them
            if (opponent < 0 || !RingProgress.IsBoss(opponent) || t < BeltAt) return;
            float b = t - BeltAt, drop = Mathf.Exp(-b * 9f) * Mathf.Cos(b * 16f);
            Mid(RingSheet.Soft, _w * 0.5f, 210f, 8f, new Color(1f, 0.86f, 0.45f, 0.75f * a * Mathf.Clamp01(b * 5f)));
            Mid(RingSheet.Belts[RingProgress.PlaceOf(opponent)], _w * 0.5f, 210f - 260f * drop, 1.7f, White(a));
        }

        /// <summary>The title: the name, one or two people, and the way up (or the two who are about to box).</summary>
        public void Title(int people, int pick, RingProgress progress, RingSeries series, bool[] there, bool[] ready, bool close, bool remote)
        {
            float t = Time.unscaledTime;
            Mid(RingSheet.Title, _w * 0.5f, 138f, 0.76f + 0.006f * Mathf.Sin(t * 1.8f), Color.white);
            // one or two: up and down
            for (int i = 0; i < 2; i++)
            {
                bool on = people == i + 1;
                float x = 128f, y = 430f + i * 150f, s = on ? 1f : 0.86f;
                Panel(new Rect(x - 74f * s, y - 62f * s, 148f * s, 124f * s), on ? 1f : 0.55f);
                Mid(i == 0 ? RingSheet.One : RingSheet.Two, x, y - 3f, s, White(on ? 1f : 0.55f));
            }
            if (remote)
            {
                Mid(RingSheet.Chevron, 128f, 336f - 4f * Mathf.Sin(t * 4f), 1f, White(people == 2 ? 1f : 0.35f), -90f);
                Mid(RingSheet.Chevron, 128f, 674f + 4f * Mathf.Sin(t * 4f), 1f, White(people == 1 ? 1f : 0.35f), 90f);
            }
            if (people == 1) Ladder(pick, progress, remote, t);
            else Pair(series, there, ready, close, t);
        }

        void Ladder(int pick, RingProgress progress, bool remote, float t)
        {
            const float slot = 112f, gap = 34f;
            float wide = slot * 12f + gap * 2f, x0 = (_w - wide) * 0.5f, y = 944f;
            Panel(new Rect(x0 - 40f, y - 92f, wide + 80f, 190f), 0.97f);
            for (int i = 0; i < RingRoster.Opponents.Length; i++)
            {
                float x = x0 + (i + 0.5f) * slot + i / RingProgress.InPlace * gap;
                bool open = progress.Open(i), on = i == pick;
                float lift = on ? 14f + 3f * Mathf.Sin(t * 4f) : 0f, s = on ? 1.08f : 0.74f;
                if (on) Face(RingSheet.Faces[i], x, y - 16f - lift, s, Of(i));
                else Mid(RingSheet.Faces[i], x, y - 16f, s, open ? Color.white : new Color(0.26f, 0.21f, 0.32f, 0.42f));
                if (!open) Mid(RingSheet.Lock, x, y - 14f, 0.9f, Color.white);
                if (progress.Beaten(i))
                    for (int k = 0; k < 3; k++) Mid(k < progress.StarsOf(i) ? RingSheet.Star : RingSheet.StarOff, x + (k - 1) * 27f, y + 58f + (k == 1 ? 4f : 0f), 0.66f, Color.white);
                if (RingProgress.IsBoss(i))
                {
                    // what they keep until they are beaten
                    int place = RingProgress.PlaceOf(i);
                    if (!progress.Belt(place)) Mid(RingSheet.Belts[place], x, y + 60f, 0.40f, White(0.9f));
                }
            }
            Go(x0 + wide + 40f + 70f, y, t);
            if (!remote) return;
            float nudge = 4f * Mathf.Sin(t * 5f);
            Mid(RingSheet.Chevron, x0 - 70f - nudge, y, 1f, White(pick > 0 ? 1f : 0.35f), 0f, true);
        }

        /// <summary>OK goes on.</summary>
        void Go(float x, float y, float t) => Mid(RingSheet.Ok, Mathf.Min(x, _w - 70f), y, 1f + 0.05f * Mathf.Sin(t * 5f), Color.white);

        void Pair(RingSeries series, bool[] there, bool[] ready, bool close, float t)
        {
            float y = 930f;
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f, x = _w * 0.5f + s * 360f;
                Panel(new Rect(x - 250f, y - 116f, 500f, 232f), 0.97f);
                Face(i == 0 ? RingSheet.FaceYou : RingSheet.FaceYou2, x + s * 140f, y - 2f, 1.3f, i == 0 ? Red : Blue);
                // step in; hands up; ready
                if (ready[i]) Mid(RingSheet.Tick, x - s * 90f, y - 2f, 2f, Color.white);
                else
                {
                    var p = !there[i] ? RingSheet.StepIn : close ? RingSheet.MoveStand : Mathf.Repeat(t, 1.2f) < 0.6f ? RingSheet.MoveStand : RingSheet.MoveReady;
                    float size = there[i] ? 0.78f : 0.66f, foot = y + 96f;
                    if (there[i]) _batch.Image(new Rect(x - s * 90f - p.W * size * 0.5f, foot - p.H * size, p.W * size, p.H * size), p.Uv, Color.white);
                    else Mid(p, x - s * 90f, y - 2f, size, Color.white);
                    if (there[i] && close) Mid(RingSheet.Chevron, x + s * (20f + 6f * Mathf.Sin(t * 6f)), y, 1.3f, Color.white, 0f, i == 0);
                }
            }
            if (series.Won[0] + series.Won[1] > 0) Score(series, y);
            if (there[0] && there[1]) Go(_w * 0.5f + 710f, y, t);
        }

        void Score(RingSeries series, float y)
        {
            Mid(RingSheet.Clock, _w * 0.5f, y, 1.1f, Color.white);
            Number(new[] { Mathf.Min(9, series.Won[0]), -1, Mathf.Min(9, series.Won[1]) }, _w * 0.5f, y - 2f, 1.15f, Color.white);
        }

        /// <summary>After it: the word, the stars it gave, perhaps a belt, and how to go on: two punches (or OK), against whom.</summary>
        public void Over(int winner, int opponent, int next, int stars, int fresh, int belt, RingSeries series, float t)
        {
            bool two = opponent < 0, champion = belt == 2;
            var word = winner < 0 ? RingSheet.WordDraw.Now : two ? (winner == 0 ? RingSheet.WordWinsRed : RingSheet.WordWinsBlue).Now :
                winner == 1 ? RingSheet.WordLost.Now : champion ? RingSheet.WordChampion.Now : RingSheet.WordWon.Now;
            float pop = 1f + 0.6f * Mathf.Exp(-t * 11f) * Mathf.Cos(t * 20f);
            Mid(word, _w * 0.5f, 120f, 1.1f * pop, White(Mathf.Clamp01(t / 0.06f)));
            if (!two && winner == 0)
                for (int k = 0; k < 3; k++)
                {
                    float at = t - 0.7f - k * 0.32f;
                    bool has = k < stars;
                    float s = has && at > 0f ? 1f + 0.7f * Mathf.Exp(-at * 12f) : 1f;
                    float x = _w * 0.5f + (k - 1) * 138f, y = 262f + (k == 1 ? 14f : 0f);
                    Mid(RingSheet.BigStarOff, x, y, 1f, White(Mathf.Clamp01((t - 0.4f) / 0.2f)));
                    if (has && at > 0f) Mid(RingSheet.BigStar, x, y, s, Color.white);
                }
            if (belt >= 0 && t > 1.9f)
            {
                float b = t - 1.9f, s = 1.9f * (1f + 0.8f * Mathf.Exp(-b * 10f) * Mathf.Cos(b * 18f));
                Mid(RingSheet.Soft, _w * 0.5f, 900f, 9f, new Color(1f, 0.86f, 0.45f, 0.7f * Mathf.Clamp01(b * 4f)));
                Mid(RingSheet.Belts[belt], _w * 0.5f, 900f, s, White(Mathf.Clamp01(b / 0.08f)));
            }
            float a = Mathf.Clamp01((t - (belt >= 0 ? 3.2f : 1.8f)) / 0.3f);
            if (a <= 0f) return;
            if (two)
            {
                float sx = 330f, sy = 920f + (1f - a) * 240f;
                Panel(new Rect(sx - 250f, sy - 118f, 500f, 236f), a);
                Face(RingSheet.FaceYou, sx - 158f, sy, 1.2f, Red, a);
                Face(RingSheet.FaceYou2, sx + 158f, sy, 1.2f, Blue, a);
                Number(new[] { Mathf.Min(9, series.Won[0]), -1, Mathf.Min(9, series.Won[1]) }, sx, sy, 1.4f, White(a));
            }
            // the small person punches, twice: so do you
            float px = _w - 330f, py = 920f + (1f - a) * 240f;
            Panel(new Rect(px - 250f, py - 118f, 500f, 236f), a);
            var p = Mathf.Repeat(t, 1.7f) is < 0.25f or > 0.55f and < 0.8f ? RingSheet.MoveJab : RingSheet.MoveGuard;
            const float size = 0.76f;
            _batch.Image(new Rect(px - 172f - p.W * size * 0.5f, py + 98f - p.H * size, p.W * size, p.H * size), p.Uv, White(a));
            Mid(RingSheet.Chevron, px - 40f + 5f * Mathf.Sin(t * 5f), py, 1.2f, White(a));
            if (two) Mid(RingSheet.Two, px + 124f, py, 1.3f, White(a));
            else Face(RingSheet.Faces[next], px + 124f, py, 1.36f, Of(next), a);
        }
    }
}
