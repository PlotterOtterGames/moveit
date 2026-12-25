using MoveIt.Games;
using UnityEngine;

namespace MoveIt.Shell
{
    /// <summary>
    /// What one sees when the box is switched on: the coral ball that jumped in the dark while Android started (its last picture, and the app's window until now) ducks and jumps out at the
    /// top; it falls in again, every letter jumps up under it and throws it on to the next, and the last one, the u, catches it: it is
    /// its head. Then the first world opens, the logo goes to its corner and the cards come up. Any key skips it. Each hit makes its sound the moment it is drawn.
    /// </summary>
    public sealed class HomeIntro
    {
        const float High = 300f;
        /// <summary>When the ball meets each letter, when the u has it, when the world opens, when the cards come, when all is done.</summary>
        static readonly float[] Hits = { 0.55f, 0.86f, 1.17f, 1.48f, 1.98f };
        const float Opens = 2.62f, Cards = 2.86f, Ends = 3.75f, Fly = 0.62f;
        /// <summary>Before all that the ball lies still a moment, ducks, and is off (as make_branding.py's ball_frame has it).</summary>
        const float Lead = 0.74f, Lies = 0.14f, Ducks = 0.18f, Floor = 648f, Rest = 43.2f;
        static readonly float[] Notes = { 1f, 1.2599f, 1.4983f, 1.8877f };      // C, E, G, B

        public bool Running { get; private set; }
        /// <summary>The home screen's own signs show so much (0 .. 1).</summary>
        public float Signs => Running ? Mathf.Clamp01((_t - Opens - 0.75f) / 0.3f) : 1f;
        /// <summary>The logo has reached its corner: the home screen draws it.</summary>
        public bool LogoHome => !Running || _t >= Opens + Fly;
        float _t;
        int _hits, _frames;
        bool _opened, _cards, _off;

        public void Start(HomeStage stage)
        {
            Running = true;
            _t = -Lead;
            _hits = _frames = 0;
            _opened = _cards = _off = false;
            stage.Night();
        }

        public void Skip(HomeStage stage)
        {
            if (!Running) return;
            if (!_opened) stage.OpenFromNight();
            if (!_cards) stage.ComeUp();
            _opened = _cards = true;
            Running = false;
        }

        public void Update(HomeStage stage, float dt)
        {
            if (!Running) return;
            // (the app has only just started: its first pictures come late and unevenly)
            if (++_frames < 4) return;
            _t += Mathf.Min(dt, 1f / 24f);
            if (!_off && _t >= Lies + Ducks - Lead)
            {
                _off = true;
                GameAudio.Sfx("boot_note", 0.55f, 0.7492f, 0f);      // (the G under the first C)
            }
            while (_hits < Hits.Length && _t >= Hits[_hits])
            {
                if (_hits < 4) GameAudio.Sfx("boot_note", 0.9f, Notes[_hits], 0f);
                else GameAudio.Sfx("boot_catch", 1f, 1f, 0f);
                _hits++;
            }
            if (!_opened && _t >= Opens)
            {
                _opened = true;
                stage.OpenFromNight();
                GameAudio.Sfx("home_open", 0.7f, 1f, 0f);
            }
            if (!_cards && _t >= Cards)
            {
                _cards = true;
                stage.ComeUp();
            }
            if (_t >= Ends) Running = false;
        }

        static float Out(float k) => 1f - Mathf.Pow(1f - Mathf.Clamp01(k), 3f);
        static float InOut(float k)
        {
            k = Mathf.Clamp01(k);
            return k * k * (3f - 2f * k);
        }

        /// <summary>Where on the screen the ball meets letter i: on its top (the t's stem, the n's shoulder, the d's stem), at last between the u's arms.</summary>
        static Vector2 Meets(int i, float x, float y)
        {
            var at = HomeSheet.LogoAt;
            float r = at[5].width / 2f * High;
            if (i == 4) return new Vector2(x + at[5].center.x * High, y + at[5].center.y * High);
            float across = i == 0 ? 0.42f : i == 3 ? 0.86f : 0.5f;
            return new Vector2(x + (at[i].x + at[i].width * across) * High, y + at[i].y * High - r);
        }

        /// <summary>The logo and the ball; dark: whether the world that opens is; w: the screen's width, corner: where the logo lives after.</summary>
        public void Draw(HomePaint p, float w, Rect corner, bool dark)
        {
            if (!Running || LogoHome) return;
            float x = w / 2f - HomeSheet.LogoWide * High / 2f, y = 540f - High * 0.52f, high = High;
            float r = HomeSheet.LogoAt[5].width / 2f * High;
            if (_t < 0f)
            {
                Leaves(p, w / 2f, r, _t + Lead);
                return;
            }
            if (_t >= Opens)
            {
                float k = InOut((_t - Opens) / Fly);
                high = Mathf.Lerp(High, corner.height, k);
                x = Mathf.Lerp(x, corner.x, k);
                y = Mathf.Lerp(y, corner.y, k);
                var ink = Color.Lerp(Color.white, dark ? Color.white : HomePaint.Night, Mathf.Clamp01((k - 0.10f) * 5f));
                var fig = Color.Lerp(HomePaint.Sun, dark ? HomePaint.Sun : HomePaint.Coral, Mathf.Clamp01((k - 0.10f) * 5f));
                var head = Color.Lerp(HomePaint.Coral, dark ? HomePaint.Coral : HomePaint.Grape, Mathf.Clamp01((k - 0.10f) * 5f));
                for (int i = 0; i < 5; i++) p.LogoPiece(i, x, y, high, i < 4 ? ink : fig);
                var h = HomeSheet.LogoAt[5];
                p.Disc(x + h.center.x * high, y + h.center.y * high, h.width / 2f * high, head);
                return;
            }
            // the u has it: it goes down with it, then up in the air for joy
            float joy = 0f, bow = 1f;
            if (_t > Hits[4])
            {
                float k = _t - Hits[4];
                bow = 1f - 0.20f * Mathf.Exp(-k * 9f) * Mathf.Cos(k * 26f);
                float hop = Mathf.Clamp01((k - 0.13f) / 0.36f);
                joy = 4f * hop * (1f - hop) * 46f;
            }
            for (int i = 0; i < 5; i++)
            {
                // it comes up a moment before the ball is there, and gives way under it
                float k = _t - (Hits[i] - 0.13f);
                if (k <= 0f) continue;
                float tall = Out(k / 0.13f) * (1f + 0.10f * Mathf.Sin(Mathf.Clamp01(k / 0.13f) * Mathf.PI));
                float after = _t - Hits[i];
                if (after > 0f && i < 4) tall = 1f - 0.24f * Mathf.Exp(-after * 9f) * Mathf.Cos(after * 25f);
                if (after > 0f && i == 4) tall = bow;
                p.LogoPiece(i, x, y - (i == 4 ? joy : 0f), High, i < 4 ? Color.white : HomePaint.Sun, 1f, Mathf.Max(0.02f, tall));
            }
            Ball(p, x, y, r, joy, bow);
        }

        /// <summary>From where the boot animation left it: it lies there, ducks, and jumps out at the top, a little to the left: the first letter is there.</summary>
        static void Leaves(HomePaint p, float x, float r, float t)
        {
            float duck = Mathf.Clamp01((t - Lies) / Ducks), go = (t - Lies - Ducks) / (Lead - Lies - Ducks);
            float up = go > 0f ? (Floor + Rest) * go * (1.25f - 0.25f * go) : 0f, near = 1f / (1f + 0.55f * up / (2f * Rest));
            p.Oval(x - 90f * Mathf.Max(0f, go), Floor + Rest * 0.22f, Rest * 1.15f * near, Rest * 0.17f * near, HomePaint.A(Color.black, 0.42f * near));
            if (go > 0f)
            {
                float size = Mathf.Lerp(Rest, r, go);
                Trail(p, new Vector2(x - 90f * go, Floor - size - up), new Vector2(-90f, -Floor) / (Lead - Lies - Ducks), size, HomePaint.Coral);
                return;
            }
            float flat = 0.32f * Mathf.Sin(duck * Mathf.PI / 2f);
            p.Oval(x, Floor - Rest * (1f - flat), Rest * (1f + 0.55f * flat), Rest * (1f - flat), HomePaint.Coral);
        }

        void Ball(HomePaint p, float x, float y, float r, float joy, float bow)
        {
            var c = HomePaint.Coral;
            if (_t >= Hits[4])
            {
                var at = Meets(4, x, y);
                float foot = y + (HomeSheet.LogoAt[4].y + HomeSheet.LogoAt[4].height) * High;
                p.Disc(at.x, foot - (foot - at.y) * bow - joy, r, c);
                return;
            }
            int i = 0;
            while (i < 4 && _t >= Hits[i]) i++;
            Vector2 to = Meets(i, x, y), from;
            float t0, up;
            if (i == 0)
            {
                // it falls in from above, from a little to the left
                from = new Vector2(to.x - 150f, -r * 2f);
                float k = Mathf.Clamp01(_t / Hits[0]);
                Trail(p, new Vector2(Mathf.Lerp(from.x, to.x, k), Mathf.Lerp(from.y, to.y, k * k)), new Vector2(to.x - from.x, 2f * k * (to.y - from.y)) / Hits[0], r, c);
                return;
            }
            from = Meets(i - 1, x, y);
            t0 = Hits[i - 1];
            float span = Hits[i] - t0, q = (_t - t0) / span;
            up = i == 4 ? 250f : 92f;
            float high = 4f * q * (1f - q) * up;
            var now = new Vector2(Mathf.Lerp(from.x, to.x, q), Mathf.Lerp(from.y, to.y, q) - high);
            Trail(p, now, new Vector2(to.x - from.x, to.y - from.y - 4f * (1f - 2f * q) * up) / span, r, c);
        }

        /// <summary>The ball, drawn out a little the way it flies.</summary>
        static void Trail(HomePaint p, Vector2 at, Vector2 speed, float r, Color c)
        {
            float k = Mathf.Clamp01(speed.magnitude / 2600f);
            var d = speed.sqrMagnitude > 1f ? speed.normalized : Vector2.down;
            float along = r * 0.42f * k, thin = r * (1f - 0.12f * k);
            p.Stroke(at - d * along, at + d * along, thin * 2f, c);
        }
    }
}
