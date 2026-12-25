using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>The ride's screen (pictures: tools/ride/hud.py): while it goes only the balloons one has, and the small white person until a move has been made; afterwards the picture the ride's
    /// camera took. Everything in one <see cref="HudBatch"/> draw (the picture its second texture), in units of a 1080 screen.</summary>
    public sealed class RideHud
    {
        readonly HudBatch _batch;
        public float W { get; private set; } = 1920f;
        float _time, _fade, _fadeRate, _flash;
        readonly float[] _popped = { 9f, 9f };
        static readonly Color Ink = new Color(0.231f, 0.149f, 0.278f);
        public static readonly Color[] Seats = { new Color(0.949f, 0.337f, 0.290f), new Color(1f, 0.753f, 0.180f) };

        public RideHud(Texture sheet, Texture photo) { _batch = new HudBatch(sheet, photo); }
        public void Dispose() => _batch.Dispose();

        /// <summary>White for a moment: a cut between two pictures.</summary>
        public void Fade(float seconds) { _fade = 1f; _fadeRate = 1f / Mathf.Max(0.05f, seconds); }
        public void Flash() => _flash = 1f;
        public void Got(int seat) => _popped[seat] = 0f;
        public void Step(float dt)
        {
            _time += dt;
            _popped[0] += dt; _popped[1] += dt;
            _fade = Mathf.Max(0f, _fade - dt * _fadeRate);
            _flash = Mathf.Max(0f, _flash - dt * 2.8f);
        }

        public void Begin(float width) { W = width; _batch.Clear(); }
        public void Draw(Matrix4x4 gui)
        {
            float white = Mathf.Max(_fade, _flash * _flash);
            if (white > 0.004f) Fill(new Rect(0f, 0f, W, 1080f), White(white));
            _batch.Draw(gui);
        }

        static Color White(float a) => new Color(1f, 1f, 1f, a);
        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        static float Come(float t) => t <= 0f ? 0f : 1f - Mathf.Exp(-t * 10f) * Mathf.Cos(t * 14f);

        void Mid(in RidePicture p, float x, float y, float size, float alpha = 1f, float degrees = 0f) => Mid(p, x, y, size, White(alpha), degrees);
        void Mid(in RidePicture p, float x, float y, float size, Color tint, float degrees = 0f) => _batch.Image(new Rect(x - p.W * size * 0.5f, y - p.H * size * 0.5f, p.W * size, p.H * size), p.Uv, tint, degrees);
        void Fill(Rect r, Color c)
        {
            var u = RideSheet.White.Uv;
            _batch.Image(r, new Rect(u.center.x, u.center.y, 0f, 0f), c);
        }

        const float Close = 13f;
        static float Wide(int n, float size)
        {
            float w = 0f;
            foreach (char c in Mathf.Max(0, n).ToString()) w += (RideSheet.Digits[c - '0'].W - Close) * size;
            return w + Close * size;
        }
        /// <summary>A number from its left edge.</summary>
        void Number(int n, float x, float y, float size, Color tint)
        {
            foreach (char c in Mathf.Max(0, n).ToString())
            {
                var p = RideSheet.Digits[c - '0'];
                _batch.Image(new Rect(x, y - p.H * size * 0.5f, p.W * size, p.H * size), p.Uv, tint);
                x += (p.W - Close) * size;
            }
        }

        // ---- the ride

        /// <summary>The balloons somebody has: on the left; a second rider's on the right.</summary>
        public void Count(int seat, int players, int n)
        {
            var p = players == 1 ? RideSheet.Balloon : seat == 0 ? RideSheet.BalloonRed : RideSheet.BalloonYellow;
            float t = _popped[seat], beat = 1f + 0.30f * Mathf.Exp(-t * 12f), size = 0.98f, y = 92f;
            float wide = p.W * 0.95f + 4f + Wide(n, size), x = seat == 0 ? 46f : W - 46f - wide;
            Mid(p, x + p.W * 0.475f, y + 6f, 0.95f * beat, 1f, 7f * Mathf.Exp(-t * 5f) * Mathf.Sin(t * 22f));
            Number(n, x + p.W * 0.95f + 4f, y, size, Color.white);
        }

        /// <summary>The small person does what comes next.</summary>
        public void Hint(in RidePicture p, float x, float age)
        {
            float k = Come(age);
            Mid(p, x, 928f - 9f * Mathf.Abs(Mathf.Sin(_time * 4.4f)), k * 0.98f);
        }

        /// <summary>Somebody has to come back before the camera.</summary>
        public void StepIn(float x, float wide)
        {
            Fill(new Rect(x - wide * 0.5f, 0f, wide, 1080f), new Color(1f, 1f, 1f, 0.40f));
            Mid(RideSheet.Come, x, 560f, 1.5f * (1f + 0.03f * Mathf.Sin(_time * 4f)));
        }

        /// <summary>A line of text (what the camera needs changed: rare).</summary>
        public void Say(string text, float x, float y)
        {
            float w = Mathf.Min(W - 80f, 100f + text.Length * 17.5f);
            var p = RideSheet.Pill;
            _batch.Nine(new Rect(x - w * 0.5f, y - 45f, w, 90f), 44f, p.Uv, new Vector2(p.Uv.width * 44f / p.W, p.Uv.height * 44f / p.H), Color.white, fromSheet: true);
            _batch.Text(GUI.skin.font, new Rect(x - w * 0.5f, y - 45f, w, 88f), text, 34, FontStyle.Bold, Ink, TextAnchor.MiddleCenter);
        }

        // ---- before and after

        /// <summary>Both hands up starts it (or OK).</summary>
        public void Start(float x, bool there, bool ready, Color colour, int count, bool ok, float y = 868f)
        {
            if (!there) Mid(RideSheet.Come, x, y, 1.0f, ok ? 1f : 0.7f);
            else
            {
                Mid(RideSheet.Hands, x, y, ready ? 1.1f : 1.04f + 0.04f * Mathf.Sin(_time * 5f), colour);
                if (ready) Mid(RideSheet.Tick, x + 84f, y - 96f, 1f);
            }
            if (count > 0) Number(count, x - Wide(count, 0.7f) * 0.5f, y + 20f, 0.7f, Color.white);
            if (ok) Mid(RideSheet.Ok, x + 128f, y + 78f, 0.86f);
        }

        /// <summary>The name, which ride it is and how well it went the best time, one or two riders.</summary>
        public void Title(int ride, int best, int players, bool camera, float age)
        {
            var logo = RideSheet.Logo;
            // (on the right: on the left the big wheel turns)
            Mid(logo, W - 88f - logo.W * 0.40f, 196f, Come(age) * 0.80f, 1f, -2f);
            float k = Ease((age - 0.15f) / 0.25f), x = W - 560f + (1f - k) * 640f;
            Ticket(ride, x + 90f, 392f, 1f);
            for (int i = 0; i < 3; i++) Mid(i < RideRules.StarsFor(best / 100f) ? RideSheet.StarOn : RideSheet.StarOff, x + 236f + i * 82f, 392f, 0.66f, best > 0 ? 1f : 0.55f);
            // who rides
            float y = 962f, cx = 224f - (1f - k) * 500f, d = 5f * Mathf.Sin(_time * 5f);
            Mid(players == 1 ? RideSheet.One : RideSheet.Two, cx, y, 1.12f);
            var c = RideSheet.Chevron;
            _batch.Image(new Rect(cx - 118f - d + c.W * 0.5f, y - c.H * 0.5f, -c.W, c.H), c.Uv, White(camera ? 1f : 0.3f));
            Mid(c, cx + 118f + d, y, 1f, camera ? 1f : 0.3f);
        }

        void Ticket(int n, float x, float y, float size)
        {
            Mid(RideSheet.Ticket, x, y, size, 1f, -4f);
            float s = 0.62f * size;
            Number(n, x - Wide(n, s) * 0.5f, y, s, Color.white);
        }

        /// <summary>The picture of the ride and what one brought home.</summary>
        public void Home(int players, int[] balloons, int stars, bool best, float age)
        {
            // the picture slides in and lies a little askew
            float k = Ease(age / 0.45f), h = 640f, w = h * 4f / 3f, x = W * 0.5f - 330f, y = 470f + (1f - k) * 900f, turn = -3.5f + (1f - k) * 14f;
            var at = new Vector2(x, y);
            var paper = new Rect(x - w * 0.5f - 52f, y - h * 0.5f - 52f, w + 104f, h + 150f);
            Askew(paper, 48f, turn, at);
            _batch.Picture(new Rect(x - w * 0.5f, y - h * 0.5f, w, h), new Rect(0f, 0f, 1f, 1f), Color.white, true, turn, at);
            // the stars on its lower edge
            var q = Quaternion.Euler(0f, 0f, turn);
            for (int i = 0; i < 3; i++)
            {
                Vector2 p = at + (Vector2)(q * new Vector3((i - 1) * 132f, h * 0.5f + 34f - (i == 1 ? 10f : 0f), 0f));
                Mid(RideSheet.StarOff, p.x, p.y, 1.04f, k);
                if (i < stars) Mid(RideSheet.StarOn, p.x, p.y, 1.10f * Come(age - 0.8f - 0.32f * i), 1f, turn);
            }
            float rx = x + w * 0.5f + 270f;
            for (int s = 0; s < players; s++)
            {
                float c = Come(age - 0.45f - 0.15f * s), ry = players == 1 ? 330f : 176f + s * 176f;
                var b = players == 1 ? RideSheet.Balloon : s == 0 ? RideSheet.BalloonRed : RideSheet.BalloonYellow;
                int n = Mathf.RoundToInt(balloons[s] * Ease((age - 0.4f) / 0.9f));
                float size = 1.12f * c, wide = b.W * size + 4f + Wide(n, size);
                Mid(b, rx - wide * 0.5f + b.W * size * 0.5f, ry + 6f, size);
                Number(n, rx - wide * 0.5f + b.W * size + 4f, ry, size, Color.white);
                if (players == 2 && balloons[s] > balloons[1 - s]) Mid(RideSheet.Crown, rx - wide * 0.5f - 74f, ry - 6f, 0.95f * Come(age - 1.5f), 1f, -8f);
            }
            if (best) Mid(RideSheet.Flag, rx + 150f, players == 1 ? 316f : 130f, Come(age - 1.7f), 1f, 6f * Mathf.Sin(_time * 3f));
        }

        /// <summary>The white frame turned with its picture (nine pieces by hand: the batch's own can't turn).</summary>
        void Askew(Rect r, float border, float degrees, Vector2 pivot)
        {
            var p = RideSheet.Paper;
            float bu = p.Uv.width * 40f / p.W, bv = p.Uv.height * 40f / p.H;
            float[] xs = { r.xMin, r.xMin + border, r.xMax - border, r.xMax }, ys = { r.yMin, r.yMin + border, r.yMax - border, r.yMax };
            float[] us = { p.Uv.xMin, p.Uv.xMin + bu, p.Uv.xMax - bu, p.Uv.xMax }, vs = { p.Uv.yMax, p.Uv.yMax - bv, p.Uv.yMin + bv, p.Uv.yMin };
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                    _batch.Image(Rect.MinMaxRect(xs[i], ys[j], xs[i + 1], ys[j + 1]), Rect.MinMaxRect(us[i], vs[j + 1], us[i + 1], vs[j]), Color.white, degrees, pivot);
        }
    }
}
