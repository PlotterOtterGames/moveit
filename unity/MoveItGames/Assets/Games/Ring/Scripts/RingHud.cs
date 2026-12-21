using UnityEngine;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// Boks!'s screen, after Wii Sports Boxing's (2026-12-17; the pictures: tools/ring/hud.py): the two names with their faces low
    /// in the corners, a scoreboard between them, a pie of health beside a boxer only for a moment after it's hit, and a word of
    /// fire now and then. Everything in one <see cref="HudBatch"/> draw, in units of a 1080 screen.
    /// </summary>
    public sealed class RingHud
    {
        readonly HudBatch _batch;
        float _w = 1920f;

        // the word of fire
        RingPicture _word;
        float _wordAge = 99f, _wordFor;
        /// <summary>A word is burning (tests).</summary>
        public bool WordShows => _wordAge >= 0f && _wordAge < _wordFor;

        // the pies: how much they show, what they show
        readonly float[] _pieLeft = new float[2], _pieHealth = { 1f, 1f }, _pieMax = { 1f, 1f }, _flash = new float[2];
        readonly Vector2[] _pieAt = new Vector2[2];
        static readonly Color Yours = new Color(0.10f, 0.50f, 0.98f), Theirs = new Color(0.93f, 0.14f, 0.20f);
        static readonly Color YourName = new Color(0.08f, 0.36f, 0.66f), TheirName = new Color(0.36f, 0.34f, 0.30f);
        const float PieSeconds = 2.4f;

        public RingHud(Texture sheet) { _batch = new HudBatch(sheet, sheet); }
        public void Dispose() => _batch.Dispose();

        public void Clear()
        {
            _wordAge = 99f;
            for (int i = 0; i < 2; i++) { _pieLeft[i] = _flash[i] = 0f; _pieHealth[i] = _pieMax[i] = 1f; }
        }

        // ---- what happens

        public void Burn(RingPicture word, float seconds, float after = 0f)
        {
            _word = word;
            _wordAge = -after;
            _wordFor = seconds;
        }

        /// <summary>A boxer's health changed: its pie shows.</summary>
        public void ShowPie(int i, float seconds = PieSeconds) => _pieLeft[i] = Mathf.Max(_pieLeft[i], seconds);

        /// <summary>It goes again this long from now.</summary>
        public void HidePie(int i, float seconds) => _pieLeft[i] = seconds;

        /// <summary><paramref name="beside"/>: where each pie goes (the screen, 0..1 from its upper left).</summary>
        public void Step(float dt, RingFight fight, Vector2[] beside)
        {
            _wordAge += dt;
            for (int i = 0; i < 2; i++)
            {
                var f = fight.Fighters[i];
                bool up = f.Health > _pieHealth[i] + 0.02f;
                if (up) { _flash[i] = 1f; ShowPie(i); }  // it fills up again: a spark at its edge
                _pieHealth[i] = Mathf.MoveTowards(_pieHealth[i], f.Health, dt * (up ? 1.1f : 1.6f));
                _pieMax[i] = f.MaxHealth;
                _flash[i] = Mathf.Max(0f, _flash[i] - dt * 1.6f);
                _pieLeft[i] = Mathf.Max(0f, _pieLeft[i] - dt);
                _pieAt[i] = _pieLeft[i] <= 0f ? beside[i] : Vector2.Lerp(_pieAt[i], beside[i], 1f - Mathf.Exp(-9f * dt));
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

        void Put(in RingPicture p, float x, float y, float size = 1f, float alpha = 1f) => Put(p, x, y, size, new Color(1f, 1f, 1f, alpha));
        void Put(in RingPicture p, float x, float y, float size, Color tint) => _batch.Image(new Rect(x, y, p.W * size, p.H * size), p.Uv, tint);
        /// <summary>Round its middle.</summary>
        void Mid(in RingPicture p, float x, float y, float size, Color tint, float degrees = 0f) =>
            _batch.Image(new Rect(x - p.W * size * 0.5f, y - p.H * size * 0.5f, p.W * size, p.H * size), p.Uv, tint, degrees);
        void Fill(Rect r, Color c)
        {
            var u = RingSheet.White.Uv;  // (its very middle: nothing of its neighbours)
            _batch.Image(r, new Rect(u.center.x, u.center.y, 0f, 0f), c);
        }

        /// <summary>The whole screen in one colour: a cut between two pictures.</summary>
        public void Flash(float a)
        {
            if (a > 0.004f) Fill(new Rect(0f, 0f, _w, 1080f), White(a));
        }

        static Color White(float a) => new Color(1f, 1f, 1f, a);
        static RingPicture Said(in RingPicture sq, in RingPicture en) => CommonStrings.Albanian ? sq : en;

        /// <summary>The names, the scoreboard and the pies. <paramref name="choose"/>: arrows beside the other's name.</summary>
        public void Bout(RingFight fight, int opponent, float alpha, float choose)
        {
            if (alpha > 0.01f)
            {
                float down = (1f - alpha) * 120f;  // they slide in from below
                var white = White(alpha);
                // you
                Put(RingSheet.StripYou, 0f, 938f + down, 1f, alpha);
                Mid(RingSheet.FaceYou, 138f, 918f + down, 0.80f, white);
                var you = Said(RingSheet.NameYouSq, RingSheet.NameYouEn);
                Put(you, 252f, 929f + down, 1f, new Color(YourName.r, YourName.g, YourName.b, alpha));
                Them(opponent, down, alpha, choose);
                Board(fight, _w * 0.5f, 922f + down, alpha);
            }
            for (int i = 0; i < 2; i++) Pie(i);
        }

        /// <summary>Nobody there yet: whom they would box, and the arrows to change it.</summary>
        public void Choice(int opponent) => Them(opponent, 0f, 1f, 1f);

        void Them(int opponent, float down, float alpha, float choose)
        {
            Put(RingSheet.StripThem, _w - RingSheet.StripThem.W, 938f + down, 1f, alpha);
            Mid(RingSheet.Faces[opponent], _w - 138f, 918f + down, 0.80f, White(alpha));
            var name = RingSheet.Names[opponent];
            Put(name, _w - 252f - name.W, 929f + down, 1f, new Color(TheirName.r, TheirName.g, TheirName.b, alpha));
            if (choose <= 0.01f) return;
            float nudge = 5f * Mathf.Sin(Time.unscaledTime * 5f);
            var c = new Color(1f, 1f, 1f, alpha * choose);
            Mid(RingSheet.Arrow, _w - 222f - nudge, 918f + down, 0.8f, c);
            Mid(RingSheet.Arrow, _w - 54f + nudge, 918f + down, 0.8f, c, 180f);
        }

        void Board(RingFight fight, float x, float y, float alpha)
        {
            var white = White(alpha);
            Mid(RingSheet.Board, x, y, 1f, white);
            for (int r = 0; r < RingRules.Rounds; r++)
            {
                bool now = r + 1 == fight.Round;
                var p = now ? RingSheet.RoundsLit[r] : RingSheet.Rounds[r];
                Mid(p, x + (r - 1) * 54f, y - 43f, 1f, White(now ? alpha : alpha * 0.85f));
            }
            int left = Mathf.Max(0, Mathf.CeilToInt(RingRules.RoundSeconds - fight.RoundClock));
            // the last ten seconds blink
            if (left <= 10 && left > 0 && fight.Phase == FightPhase.Boxing && Mathf.Repeat(RingRules.RoundSeconds - fight.RoundClock, 1f) < 0.22f) white.a *= 0.35f;
            float yy = y + 25f;
            Mid(RingSheet.Lamps[left / 60], x - 57f, yy, 1f, white);
            Mid(RingSheet.LampColon, x - 24f, yy, 1f, white);
            Mid(RingSheet.Lamps[left % 60 / 10], x + 9f, yy, 1f, white);
            Mid(RingSheet.Lamps[left % 10], x + 61f, yy, 1f, white);
        }

        /// <summary>Health as a pie: full, it's whole; what is gone is gone from the top on, clockwise (Wii's).</summary>
        void Pie(int i)
        {
            float a = Mathf.Clamp01(_pieLeft[i] / 0.3f);
            if (a <= 0f) return;
            var at = new Vector2(Mathf.Clamp(_pieAt[i].x * _w, 110f, _w - 110f), Mathf.Clamp(_pieAt[i].y * 1080f, 110f, 800f));
            Mid(RingSheet.PieBack, at.x, at.y, 1f, White(a));
            const int parts = 20;
            float gone = (1f - Mathf.Clamp01(_pieHealth[i])) * parts;
            var c = i == 0 ? Yours : Theirs;
            c.a = a;
            var s = RingSheet.PieSlice;
            for (int k = 0; k < parts; k++)
            {
                if (k + 1 <= gone) continue;
                float from = Mathf.Max(k, gone);  // (the one that's half gone turned on, under the next)
                _batch.Image(new Rect(at.x, at.y - s.H, s.W, s.H), s.Uv, c, from >= parts - 1 ? 360f - 360f / parts : from * 360f / parts, at);
            }
            Mid(RingSheet.PieLines, at.x, at.y, 1f, White(a));
            if (_flash[i] > 0f)
            {
                float edge = (1f - _pieHealth[i]) * 6.2832f;
                var glow = Color.Lerp(i == 0 ? Yours : Theirs, Color.white, 0.6f);
                glow.a = _flash[i];
                Mid(RingSheet.Glow, at.x + 62f * Mathf.Sin(edge), at.y - 62f * Mathf.Cos(edge), 0.6f + 0.6f * _flash[i], glow, Time.unscaledTime * 90f);
            }
        }

        /// <summary>The word of fire: it comes at you out of white, stands there burning, and is gone.</summary>
        public void Word()
        {
            if (!WordShows) return;
            float t = _wordAge, left = _wordFor - _wordAge;
            float big = 1f + 1.1f * Mathf.Exp(-t * 11f) + (left < 0.2f ? (0.2f - left) * 1.2f : 0f) + 0.02f * t;
            float a = Mathf.Clamp01(t / 0.10f) * Mathf.Clamp01(left / 0.2f);
            float size = Mathf.Min(1.32f, _w * 0.62f / _word.W) * big;
            Mid(_word, _w * 0.5f, 432f, size, White(a * 0.94f));
        }

        /// <summary>Before a bout: who boxes whom.</summary>
        public void Versus(int opponent, float t, float left)
        {
            float a = Mathf.Clamp01(left / 0.2f), slide = Mathf.Exp(-t * 9f);
            // the lightning, flickering
            float flick = 0.86f + 0.14f * Mathf.Sin(t * 47f) * Mathf.Sin(t * 31f);
            var b = RingSheet.Bolt;
            float wide = b.W * 1.0f, x = _w * 0.5f;
            _batch.Image(new Rect(x - wide * 0.5f, -40f, wide * (Mathf.Repeat(t, 0.16f) < 0.08f ? 1f : -1f), 1180f), b.Uv, White(a * flick * Mathf.Clamp01(t / 0.12f)), 13f);
            float y = 700f;
            var you = RingSheet.PlateYou;
            var them = RingSheet.PlateThem;
            float px = _w * 0.5f - 18f;
            Put(you, px - you.W - slide * 900f, y, 1f, a);
            Put(them, _w * 0.5f + 18f + slide * 900f, y, 1f, a);
            // and on to the screen's edge: the plate's own last column, drawn out
            float col = 4f / you.W * you.Uv.width;
            _batch.Image(new Rect(px - you.W - slide * 900f - 600f, y, 600f, you.H), new Rect(you.Uv.x + col, you.Uv.y, 0f, you.Uv.height), White(a));
            _batch.Image(new Rect(_w * 0.5f + 18f + them.W + slide * 900f, y, 600f, them.H), new Rect(them.Uv.xMax - col, them.Uv.y, 0f, them.Uv.height), White(a));
            var mine = Said(RingSheet.NameYouSq, RingSheet.NameYouEn);
            Put(mine, px - 130f - mine.W * 1.45f - slide * 900f, y + 60f, 1.45f, a);
            Put(RingSheet.Names[opponent], _w * 0.5f + 148f + slide * 900f, y + 60f, 1.45f, a);
            float pop = 1f + 1.4f * Mathf.Exp(-t * 10f);
            Mid(RingSheet.Versus, x, 540f, 1.25f * pop, White(a * Mathf.Clamp01(t / 0.12f)));
        }

        /// <summary>After it: the word on a white band, then how to go on (two gloves: two punches) and against whom.</summary>
        public void Over(int winner, int next, float t)
        {
            float come = 1f - Mathf.Exp(-t * 8f), y = 500f, h = 230f;
            float open = Mathf.Clamp01(t / 0.22f);
            var r = new Rect(0f, y + h * 0.5f * (1f - open), _w, h * open);
            Fill(r, new Color(0.93f, 0.95f, 0.97f, 0.60f));
            for (int k = 0; k < 3; k++)  // the band's fine edges
            {
                Fill(new Rect(0f, r.yMin - 9f - k * 9f, _w, 5f - k), new Color(0.95f, 0.97f, 0.98f, (0.6f - k * 0.16f) * open));
                Fill(new Rect(0f, r.yMax + 4f + k * 9f, _w, 5f - k), new Color(0.95f, 0.97f, 0.98f, (0.6f - k * 0.16f) * open));
            }
            var word = winner == 0 ? Said(RingSheet.WonSq, RingSheet.WonEn) : winner == 1 ? Said(RingSheet.LostSq, RingSheet.LostEn) : Said(RingSheet.DrawSq, RingSheet.DrawEn);
            Mid(word, _w * 0.5f, y + h * 0.5f + 6f, 1.55f * (1f + 0.5f * (1f - come)), White(open));
            float a = Mathf.Clamp01((t - 1.6f) / 0.4f);
            if (a <= 0f) return;
            Them(next, (1f - a) * 120f, a, 1f);
            // two gloves on a card, knocking together twice: two punches and it goes on
            float beat = Mathf.Repeat(t, 1.6f);
            float Knock(float at) => Mathf.Max(0f, Mathf.Sin(Mathf.Clamp01((beat - at) / 0.24f) * Mathf.PI));
            float hit = Mathf.Max(Knock(0.15f), Knock(0.5f));
            float gx = _w - 440f, gy = 826f + (1f - a) * 60f;
            Frame(new Rect(gx - 132f, gy - 62f, 264f, 124f), a);
            var g = RingSheet.Punch;
            const float size = 1.45f;
            foreach (int s in new[] { -1, 1 })
                _batch.Image(new Rect(gx + s * (52f - 12f * hit) + s * g.W * size * 0.5f, gy - g.H * size * 0.5f, -s * g.W * size, g.H * size), g.Uv, White(a), -s * 8f);
            if (hit > 0.05f) Mid(RingSheet.Glow, gx, gy - 4f, 0.55f + 0.35f * hit, new Color(1f, 0.85f, 0.35f, hit * a));
        }

        void Frame(Rect r, float alpha)
        {
            var card = RingSheet.Card;
            _batch.Nine(r, 26f, card.Uv, new Vector2(card.Uv.width * 26f / card.W, card.Uv.height * 26f / card.H), White(alpha), fromSheet: true);
        }

        /// <summary>Nobody there: a card that says where to stand.</summary>
        public void StepIn(float alpha)
        {
            if (alpha <= 0.01f) return;
            var says = Said(RingSheet.BackSq, RingSheet.BackEn);
            var p = RingSheet.Person;
            float w = Mathf.Max(p.W * 1.25f, says.W) + 90f, h = p.H * 1.25f + says.H + 84f, x = (_w - w) * 0.5f, y = 260f;
            Frame(new Rect(x, y, w, h), alpha);
            Put(p, _w * 0.5f - p.W * 0.625f, y + 34f, 1.25f, alpha);
            Put(says, _w * 0.5f - says.W * 0.5f, y + p.H * 1.25f + 50f, 1f, alpha);
        }
    }
}
