using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>
    /// Dueli!'s screen (the pictures: tools/blade/hud.py): while they fight only the way between the
    /// two trees at the top, both faces where they stand on it, a flower for a round won. Everything in one
    /// <see cref="HudBatch"/> draw, in units of a 1080 screen. The two mode cards are the batch's second picture.
    /// </summary>
    public sealed class BladeHud
    {
        readonly HudBatch _batch;
        public float W { get; private set; } = 1920f;

        // a big word in the middle
        BladePicture _word;
        float _wordAge = 99f, _wordFor;
        public bool WordShows => _wordAge >= 0f && _wordAge < _wordFor;
        // lines in from the edges, a side each
        readonly float[] _shock = { 99f, 99f }, _hard = new float[2];
        const float ShockSeconds = 0.42f;
        float _fade, _fadeRate;
        Color _fadeTo = new Color32(255, 247, 234, 255);
        // the flowers as they open
        readonly float[] _flowerAge = { 99f, 99f, 99f };
        int _flowers;
        readonly float[] _corner = new float[2];
        /// <summary>The screen's cream, its ink and its blossom.</summary>
        public static readonly Color Cream = new Color32(255, 247, 234, 255), Ink = new Color32(62, 50, 84, 255), Rose = new Color32(238, 96, 142, 255);

        public BladeHud(Texture sheet, Texture cards) { _batch = new HudBatch(sheet, cards); }
        public void Dispose() => _batch.Dispose();

        // ---- what happens

        public void Word(BladeWord word, float seconds, float after = 0f) { _word = word.Now; _wordAge = -after; _wordFor = seconds; }
        public void NoWord() => _wordAge = 99f;
        public void Shock(int side, float hard) { _shock[side] = 0f; _hard[side] = hard; }
        /// <summary>The whole screen in one colour for a moment: a cut between two pictures.</summary>
        public void Fade(float seconds, Color? to = null) { _fade = 1f; _fadeRate = 1f / Mathf.Max(0.05f, seconds); _fadeTo = to ?? Cream; }
        public void ClearRounds() { _flowers = 0; for (int i = 0; i < _flowerAge.Length; i++) _flowerAge[i] = 99f; }

        public void Step(float dt)
        {
            _wordAge += dt;
            for (int i = 0; i < 2; i++) _shock[i] += dt;
            for (int i = 0; i < _flowerAge.Length; i++) _flowerAge[i] += dt;
            _fade = Mathf.Max(0f, _fade - dt * _fadeRate);
        }

        // ---- drawn (inside OnGUI's repaint)

        public void Begin(float width) { W = width; _batch.Clear(); }
        public void Draw(Matrix4x4 gui)
        {
            if (_fade > 0.004f) { var c = _fadeTo; c.a = _fade; Fill(new Rect(0f, 0f, W, 1080f), c); }
            _batch.Draw(gui);
        }

        static Color White(float a) => new Color(1f, 1f, 1f, a);
        public static float Pop(float t) => t < 0f ? 0f : 1f + 0.9f * Mathf.Exp(-t * 13f) - 0.12f * Mathf.Exp(-t * 7f) * Mathf.Sin(t * 26f);
        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        public void Put(in BladePicture p, float x, float y, float size, float alpha = 1f) => _batch.Image(new Rect(x, y, p.W * size, p.H * size), p.Uv, White(alpha));
        public void Mid(in BladePicture p, float x, float y, float size, float alpha = 1f, float degrees = 0f) => Mid(p, x, y, size, White(alpha), degrees);
        public void Mid(in BladePicture p, float x, float y, float size, Color tint, float degrees = 0f) =>
            _batch.Image(new Rect(x - p.W * size * 0.5f, y - p.H * size * 0.5f, p.W * size, p.H * size), p.Uv, tint, degrees);
        void Mirrored(in BladePicture p, float x, float y, float size, float alpha) =>
            _batch.Image(new Rect(x + p.W * size * 0.5f, y - p.H * size * 0.5f, -p.W * size, p.H * size), p.Uv, White(alpha));
        public void Fill(Rect r, Color c)
        {
            var u = BladeSheet.White.Uv;   // (its very middle: nothing of its neighbours)
            _batch.Image(r, new Rect(u.center.x, u.center.y, 0f, 0f), c);
        }
        void Nine(in BladePicture p, Rect r, float border, float alpha) =>
            _batch.Nine(r, border, p.Uv, new Vector2(p.Uv.width * border / p.W, p.Uv.height * border / p.H), White(alpha), fromSheet: true);
        public void Panel(Rect r, float alpha) => Nine(BladeSheet.Panel, r, 40f, alpha);

        /// <summary>A number in the big digits round <paramref name="x"/>.</summary>
        public void Number(int n, float x, float y, float size, Color tint)
        {
            string s = Mathf.Max(0, n).ToString();
            float wide = 0f;
            foreach (char c in s) wide += BladeSheet.Digits[c - '0'].W * size * 0.92f;
            float at = x - wide * 0.5f;
            void One(in BladePicture p) { Mid(p, at + p.W * size * 0.46f, y, size, tint); at += p.W * size * 0.92f; }
            foreach (char c in s) One(BladeSheet.Digits[c - '0']);
        }

        // ---- the duel

        const float WayHalf = 320f, WayY = 104f;

        /// <summary>The way between the two trees, both faces where they stand on it: whoever is cornered stands at their tree. Slid in from
        /// above by <paramref name="show"/> (0..1).</summary>
        public void Way(in BladePicture face0, in BladePicture face1, BladeDuel duel, float show)
        {
            if (show <= 0.01f) return;
            float up = (1f - Ease(show)) * 210f, y = WayY - up, mid = W * 0.5f, dt = Time.unscaledDeltaTime;
            Fill(new Rect(mid - WayHalf, y - 6f, WayHalf * 2f, 14f), new Color(Ink.r, Ink.g, Ink.b, 0.35f));
            Fill(new Rect(mid - WayHalf, y - 3f, WayHalf * 2f, 8f), Cream);
            for (int i = 0; i < 2; i++)
            {
                var d = duel.Duellists[i];
                float side = i == 0 ? -1f : 1f;
                _corner[i] = Mathf.MoveTowards(_corner[i], d.Cornered && duel.Phase == DuelPhase.Fighting ? 1f : 0f, dt * 5f);
                float c = _corner[i], beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 11f);
                // cornered: the last stretch reddens, the tree beats
                if (c > 0f)
                {
                    float w = WayHalf * BladeRules.Corner / BladeRules.BackAt;
                    Fill(new Rect(side < 0f ? mid - WayHalf : mid + WayHalf - w, y - 3f, w, 8f), new Color(0.91f, 0.25f, 0.24f, c * (0.6f + 0.4f * beat)));
                }
                Mid(BladeSheet.Tree, mid + side * (WayHalf + 22f), y - 36f, 1f + c * (0.10f + 0.12f * beat));
            }
            // the faces, never one over the other
            float a0 = -duel.Duellists[0].Back / BladeRules.BackAt, a1 = duel.Duellists[1].Back / BladeRules.BackAt, m = (a0 + a1) * 0.5f, half = Mathf.Max((a1 - a0) * 0.5f, 0.145f);
            for (int i = 0; i < 2; i++)
            {
                float x = mid + (m + (i == 0 ? -half : half)) * (WayHalf - 34f), c = _corner[i];
                float shake = c * 4f * Mathf.Sin(Time.unscaledTime * 38f);
                Mid(i == 0 ? BladeSheet.BeadBlue : BladeSheet.BeadRed, x + shake, y + 1f, 0.74f);
                Mid(i == 0 ? face0 : face1, x + shake, y - 40f, 0.62f);
            }
            Flowers(duel, mid - WayHalf - 104f, mid + WayHalf + 104f, y - 14f, 0.86f, 1f);
        }

        /// <summary>Two places for a flower on either side, outward from <paramref name="left"/> and <paramref name="right"/>.</summary>
        void Flowers(BladeDuel duel, float left, float right, float y, float size, float alpha)
        {
            while (_flowers < duel.Results.Count) _flowerAge[Mathf.Min(_flowers++, 2)] = 0f;
            for (int i = 0; i < 2; i++)
            {
                int k = 0;
                float x0 = i == 0 ? left : right, step = (i == 0 ? -62f : 62f) * size;
                for (int r = 0; r < duel.Results.Count; r++)
                    if (duel.Results[r] == i) { float t = _flowerAge[Mathf.Min(r, 2)]; Mid(BladeSheet.Flower, x0 + step * k++, y, size * Pop(t), alpha, 220f * Mathf.Exp(-t * 6f)); }
                for (; k < BladeRules.RoundsToWin; k++) Mid(BladeSheet.FlowerNone, x0 + step * k, y, size, alpha * 0.9f);
            }
        }

        /// <summary>The rounds alone, large (somebody has just won one).</summary>
        public void Rounds(BladeDuel duel, float alpha) => Flowers(duel, W * 0.5f - 60f, W * 0.5f + 60f, 104f, 1.35f, alpha);

        /// <summary>The two come from under their trees: who they are, which round.</summary>
        public void Meet(in BladePicture name0, in BladePicture name1, in BladePicture round, BladeDuel duel, float t, float left)
        {
            float a = Ease(t / 0.18f) * Ease(left / 0.18f);
            if (a <= 0f) return;
            float come = (1f - (1f - Mathf.Exp(-t * 9f))) * 260f;
            Mid(name0, W * 0.255f - come, 902f, 1.12f, a);
            Mid(name1, W * 0.745f + come, 902f, 1.12f, a);
            Mid(round, W * 0.5f, 902f, 1f, a);
            if (duel.Results.Count > 0) Flowers(duel, W * 0.255f + 31f, W * 0.745f - 31f, 812f, 1f, a);
        }

        /// <summary>The last seconds.</summary>
        public void Seconds(float left)
        {
            if (left > 10f || left <= 0f) return;
            int n = Mathf.CeilToInt(left);
            float t = n - left;
            Number(n, W * 0.5f, 226f, 1.15f * Pop(t), White(Mathf.Clamp01(0.95f - t * 0.35f)));
        }

        /// <summary>The big word ("Lufto!"): it comes at you, stands and is gone.</summary>
        public void BigWord(float y = 262f)
        {
            if (!WordShows) return;
            float left = _wordFor - _wordAge, a = Mathf.Clamp01(_wordAge / 0.07f) * Mathf.Clamp01(left / 0.16f);
            float s = Mathf.Min(1.25f, W * 0.7f / _word.W) * Pop(_wordAge) * (left < 0.16f ? 1f + (0.16f - left) * 2f : 1f);
            Mid(_word, W * 0.5f, y, s, a);
        }

        /// <summary>The edges of <paramref name="r"/> glow red for a moment: that player was hit.</summary>
        public void Struck(int side, Rect r)
        {
            float t = _shock[side] / ShockSeconds;
            if (t >= 1f) return;
            float left = (1f - t) * (1f - t), hard = _hard[side];
            var u = BladeSheet.Glow.Uv;
            _batch.Image(r, new Rect(u.x + u.width * 0.01f, u.y + u.height * 0.01f, u.width * 0.98f, u.height * 0.98f), new Color(0.92f, 0.22f, 0.30f, (0.30f + 0.30f * hard) * left));
        }

        /// <summary>"Again", with the two arrows, low on the left.</summary>
        public void ReplayTag(float t)
        {
            float a = 0.55f + 0.45f * Mathf.Cos(t * 5f), come = 1f - Mathf.Exp(-t * 10f);
            var w = BladeSheet.Replay.Now;
            Mid(BladeSheet.PlayMarks, 122f - 200f * (1f - come), 990f, 1.1f, a);
            Put(w, 196f - 200f * (1f - come), 990f - w.H * 0.5f * 1.3f, 1.3f);
        }

        /// <summary>How to hold and swing, a card each; ticked once done.</summary>
        public void Teach(float t, bool guarded, bool cut, float sinceGuard, float sinceCut)
        {
            float come = 1f - Mathf.Exp(-t * 6f);
            void Card(float x, in BladePicture p, in BladePicture says, bool done, float since)
            {
                float w = 430f, h = 390f, y = 610f + (1f - come) * 500f;
                Panel(new Rect(x - w * 0.5f, y, w, h), 1f);
                Mid(p, x, y + 160f, 0.98f + (done ? 0f : 0.03f * Mathf.Sin(t * 4f)));
                float s = Mathf.Min(1f, (w - 56f) / says.W);
                Mid(says, x, y + 336f, s);
                if (done) Mid(BladeSheet.Check, x + 150f, y + 60f, 0.8f * Pop(since));
            }
            Card(W * 0.5f - 620f, BladeSheet.PictureGuard, BladeSheet.HowGuard.Now, guarded, sinceGuard);
            Card(W * 0.5f + 640f, BladeSheet.PictureCut, BladeSheet.HowCut.Now, cut, sinceCut);
        }

        /// <summary>After it: the word on a pale band, then what next.</summary>
        public void Over(in BladePicture word, float t, in BladePicture go, in BladePicture other, int chosen, float buttons, int newFoe = -1)
        {
            float open = Ease(t / 0.12f);
            float x = W * 0.685f;
            Mid(word, x, 520f, Mathf.Min(1.25f, W * 0.5f / word.W) * Pop(t), open);
            if (newFoe >= 0 && t > 0.9f)
            {
                float p = Pop(t - 0.9f);
                Panel(new Rect(x - 300f, 170f, 600f, 200f), Mathf.Clamp01((t - 0.9f) * 6f));
                Mid(BladeSheet.Faces[newFoe], x - 190f, 266f, 1.0f * p);
                var n = BladeSheet.NewFoe.Now;
                Mid(n, x + 80f, 312f, Mathf.Min(0.9f, 320f / n.W), Ink);
                Mid(BladeSheet.Names[newFoe], x + 80f, 240f, 0.8f, Ink);
            }
            if (buttons > 0f) Buttons(go, other, chosen, 740f, buttons);
        }

        public void Buttons(in BladePicture go, in BladePicture other, int chosen, float y, float show)
        {
            float a = Ease(show), dy = (1f - a) * 140f, x = W * 0.685f;
            Button(go, x - 190f, y + dy, 340f, chosen == 0, a);
            Button(other, x + 190f, y + dy, 340f, chosen == 1, a);
        }

        public void Button(in BladePicture word, float x, float y, float w, bool on, float alpha)
        {
            float s = on ? 1.05f + 0.015f * Mathf.Sin(Time.unscaledTime * 5f) : 0.94f;
            Nine(on ? BladeSheet.ButtonOn : BladeSheet.ButtonOff, new Rect(x - w * 0.5f * s, y - 46f * s, w * s, 92f * s), 40f, alpha);
            var ink = on ? Color.white : Ink;
            ink.a = alpha;
            Mid(word, x, y - 3f, Mathf.Min(1f, (w - 70f) / word.W) * s, ink);
        }

        /// <summary>Nobody there: a card that says where to stand. In a part of the screen for one of two.</summary>
        public void StepIn(float middle, float alpha, bool both = false)
        {
            if (alpha <= 0.01f) return;
            var says = both ? BladeSheet.BothIn.Now : BladeSheet.Back.Now;
            var p = BladeSheet.Person;
            float w = Mathf.Max(p.W * 1.15f, says.W) + 100f, h = p.H * 1.15f + says.H + 100f, x = middle - w * 0.5f, y = 330f;
            Panel(new Rect(x, y, w, h), alpha);
            Put(p, middle - p.W * 0.575f, y + 40f, 1.15f, alpha);
            Put(says, middle - says.W * 0.5f, y + p.H * 1.15f + 56f, 1f, alpha);
        }

        // ---- the menu

        public static readonly Rect[] Cards = { new Rect(0f, 0f, 0.5f, 1f), new Rect(0.5f, 0f, 0.5f, 1f) };
        static readonly BladeWord[] Modes = { BladeSheet.ModeDuel, BladeSheet.ModeCut };

        public struct MenuLook
        {
            public int Mode, Row, Level, Open, Done, Players;
            public BladeProgress Progress;
            /// <summary>Seconds since it opened, since the mode changed; how far a card is cut open (0..1).</summary>
            public float Clock, Since, Chosen;
            public bool Camera;
            /// <summary>How far each card has come forward (0..1).</summary>
            public float[] Near;
        }

        public void Menu(in MenuLook m)
        {
            float come = 1f - Mathf.Exp(-m.Clock * 5f);
            Mid(BladeSheet.Title, W * 0.5f, 138f - (1f - come) * 300f, 1f);
            // the two games, the chosen one in front
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < 2; i++)
                {
                    bool on = i == m.Mode;
                    if (on != (pass == 1)) continue;
                    float near = m.Near[i], x = W * 0.5f + (i - 0.5f) * 560f;
                    float s = Mathf.Lerp(0.80f, 1.04f, near) * (on ? 1f + 0.012f * Mathf.Sin(m.Clock * 2.6f) : 1f);
                    Card(i, x, 520f + (1f - come) * 700f, 430f * s, on, Mathf.Lerp(0.78f, 1f, near), on ? m.Chosen : 0f);
                }
            float a = come * (1f - m.Chosen);
            bool solo = m.Players == 1;
            if (solo) Levels(m, a);
            Players(m, a, solo ? 1006f : 900f);
        }

        void Card(int i, float x, float y, float size, bool on, float light, float cut)
        {
            var uv = Cards[i];
            float h = size * 0.5f;
            var c = new Color(light, light, light, 1f);
            var word = Modes[i].Now;
            if (cut > 0f)
            {
                // cut in two along a slant: the upper part slides off
                float go = cut * cut * 90f, slant = 0.16f;
                Vector2 P(float px, float py) => new Vector2(x + (px - 0.5f) * size, y + (py - 0.5f) * size);
                Vector2 U(float px, float py) => new Vector2(uv.x + uv.width * px, uv.yMax - uv.height * py);
                float l = 0.5f + slant, r = 0.5f - slant;
                var up = new Vector2(go * 0.9f, -go * 0.55f);
                _batch.Corners(P(0f, 0f) + up, P(1f, 0f) + up, P(1f, r) + up, P(0f, l) + up, U(0f, 0f), U(1f, 0f), U(1f, r), U(0f, l), c, true);
                _batch.Corners(P(0f, l), P(1f, r), P(1f, 1f), P(0f, 1f), U(0f, l), U(1f, r), U(1f, 1f), U(0f, 1f), c, true);
                var w = new Vector2(BladeSheet.White.Uv.center.x, BladeSheet.White.Uv.center.y);
                float fade = Mathf.Clamp01(1f - cut * 1.6f);
                var a = P(-0.45f, l + slant * 0.9f);
                var b = P(1.45f, r - slant * 0.9f);
                var side = new Vector2(slant * 2f, 1f).normalized * (16f * fade);
                _batch.Corners(a, (a + b) * 0.5f - side, b, (a + b) * 0.5f + side, w, w, w, w, White(fade), false);
                return;
            }
            _batch.Shape(new Rect(x - h, y - h, size, size), uv, c);
            Mid(word, x, y + h * 0.80f, Mathf.Min(1f, size * 0.8f / word.W) * (on ? 1.05f : 0.85f), light);
        }

        void Levels(in MenuLook m, float a)
        {
            bool on = m.Row == 1;
            int n = BladeSheet.Faces.Length;
            const float step = 146f, y = 838f;
            float x0 = W * 0.5f - (n - 1) * step * 0.5f;
            Panel(new Rect(x0 - step * 0.62f, y - 78f, (n - 1) * step + step * 1.24f, 156f), a * (on ? 1f : 0.86f));
            for (int i = 0; i < n; i++)
            {
                float x = x0 + i * step;
                bool chosen = i == m.Level, open = i <= m.Open;
                float s = chosen ? 1.0f + (on ? 0.03f * Mathf.Sin(m.Clock * 5f) : 0f) : 0.76f;
                if (open) Mid(BladeSheet.Faces[i], x, y - 6f, s * 0.86f, a);
                else { Mid(BladeSheet.Darks[i], x, y - 6f, 0.95f, a * 0.8f); Mid(BladeSheet.Lock, x + 34f, y + 34f, 0.46f, new Color(Ink.r, Ink.g, Ink.b, a * 0.8f)); }
                if (open && i < m.Done) Mid(BladeSheet.Flower, x + 44f, y + 40f, 0.74f, a);
                if (chosen && on) Mid(BladeSheet.Chevron, x, y + 62f, 0.45f, new Color(Rose.r, Rose.g, Rose.b, a), 90f);
            }
        }

        void Players(in MenuLook m, float a, float y)
        {
            bool on = m.Row == 2;
            float clock = m.Clock;
            void One(in BladePicture p, float x, bool chosen)
            {
                Nine(chosen ? BladeSheet.ButtonOn : BladeSheet.ButtonOff, new Rect(x - 100f, y - 48f, 200f, 96f), 40f, a * (chosen || on ? 1f : 0.8f));
                var tint = chosen ? Color.white : Ink;
                tint.a = a * (chosen ? 1f : 0.75f);
                Mid(p, x, y - 2f, (chosen ? 0.86f : 0.72f) * (chosen && on ? 1f + 0.04f * Mathf.Sin(clock * 5f) : 1f), tint);
            }
            One(BladeSheet.Players1, W * 0.5f - 112f, m.Players == 1);
            One(BladeSheet.Players2, W * 0.5f + 112f, m.Players == 2);
        }

        /// <summary>The remote's keys, small in the corner.</summary>
        public void Keys(float a)
        {
            float x = W - 250f, y = 1020f;
            Mid(BladeSheet.KeySides, x, y, 0.9f, a * 0.9f);
            Mid(BladeSheet.KeyUps, x + 74f, y, 0.9f, a * 0.9f);
            Mid(BladeSheet.KeyOk, x + 148f, y, 0.9f, a * 0.9f);
        }

        /// <summary>The first time at the cutting: the way the arrow shows.</summary>
        public void TeachArrow(float t)
        {
            float come = 1f - Mathf.Exp(-t * 6f), w = 620f, h = 330f, x = W * 0.5f, y = 640f + (1f - come) * 500f;
            Panel(new Rect(x - w * 0.5f, y, w, h), 1f);
            Mid(BladeSheet.ArrowBig, x - 140f, y + 135f, 0.72f, 1f, 180f);   // (the way the little one swings)
            Mid(BladeSheet.PictureCut, x + 140f, y + 135f, 0.72f, 1f);
            var says = BladeSheet.HowSlice.Now;
            Mid(says, x, y + 280f, Mathf.Min(1f, (w - 60f) / says.W));
        }

        // ---- the cutting

        /// <summary>The points as beads, each side's from its face in toward the middle.</summary>
        public void Beads(in BladePicture face0, in BladePicture face1, int left, int right, int to, float sinceLeft, float sinceRight, float show)
        {
            float y = 96f - (1f - Ease(show)) * 220f, step = 46f, from = W * 0.5f - 60f - (to - 1) * step;
            Mid(face0, from - 104f, y, 0.86f * (1f + 0.12f * Mathf.Exp(-sinceLeft * 6f)));
            Mid(face1, W - from + 104f, y, 0.86f * (1f + 0.12f * Mathf.Exp(-sinceRight * 6f)));
            for (int i = 0; i < to; i++)
            {
                Mid(i < left ? BladeSheet.BeadBlue : BladeSheet.BeadNone, from + i * step, y, i == left - 1 ? Pop(sinceLeft) : i < left ? 1f : 0.8f);
                Mid(i < right ? BladeSheet.BeadRed : BladeSheet.BeadNone, W - from - i * step, y, i == right - 1 ? Pop(sinceRight) : i < right ? 1f : 0.8f);
            }
        }

        /// <summary>Which way to cut: a big arrow, popped in.</summary>
        public void Arrow(Vector2 at, Vector2 way, float t, float size, float alpha = 1f)
        {
            float a = Mathf.Atan2(-way.y, way.x) * Mathf.Rad2Deg;
            float s = size * Pop(t) * (1f + 0.04f * Mathf.Sin(t * 12f));
            var off = new Vector2(way.x, -way.y).normalized * (10f * Mathf.Sin(t * 9f));
            Mid(BladeSheet.ArrowBig, at.x + off.x, at.y + off.y, s, alpha, a);
        }

        public void Tick(Vector2 at, float t, float size = 1f) { if (t < 0.9f) Mid(BladeSheet.Check, at.x, at.y - 40f * t, size * Pop(t), Mathf.Clamp01((0.9f - t) / 0.2f)); }

        /// <summary>Wrong or too early: the seconds it has to wait.</summary>
        public void Caution(Vector2 at, float left, float t)
        {
            if (left <= 0f) return;
            Mid(BladeSheet.Caution, at.x, at.y, 1.05f * Pop(t), 1f, 6f * Mathf.Sin(t * 30f) * Mathf.Exp(-t * 6f));
            Number(Mathf.CeilToInt(left), at.x, at.y + 124f, 0.72f, White(1f));
        }
    }
}
