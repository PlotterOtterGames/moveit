using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;

namespace MoveIt.Games.Space
{
    /// <summary>
    /// Yjet!'s screen (2026-12-24), one draw call (tools/space/hud.py's sheet): a small disc a planet of this system, and a small person who shows what to do till one has done it. No numbers, no
    /// sentences, no arrows: the way is in the world.
    /// </summary>
    public sealed class SpaceHud
    {
        readonly HudBatch _batch;
        float _w = 1920f;

        public SpaceHud(Texture sheet) { _batch = sheet != null ? new HudBatch(sheet, sheet) : null; }
        public void Dispose() => _batch?.Dispose();
        public void Begin(float width) { _w = width; _batch?.Clear(); }
        public void Draw(Matrix4x4 gui) => _batch?.Draw(gui);

        static Color White(float a) => new Color(1f, 1f, 1f, a);
        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        public static float Pop(float t) => t <= 0f ? 0f : 1f - Mathf.Exp(-t * 11f) * Mathf.Cos(t * 17f);

        void Mid(in SpacePicture p, float x, float y, float size, float alpha = 1f, float degrees = 0f, bool mirrored = false, Color? tint = null)
        {
            if (_batch == null || alpha <= 0.004f || size <= 0.01f) return;
            float w = p.W * size * (mirrored ? -1f : 1f), h = p.H * size;
            _batch.Image(new Rect(x - w * 0.5f, y - h * 0.5f, w, h), p.Uv, tint.HasValue ? new Color(tint.Value.r, tint.Value.g, tint.Value.b, alpha) : White(alpha), degrees);
        }

        void Line(Vector2 a, Vector2 b, float wide, Color c)
        {
            if (_batch == null) return;
            var u = SpaceSheet.White.Uv;
            var mid = new Rect(u.x + u.width * 0.4f, u.y + u.height * 0.4f, u.width * 0.2f, u.height * 0.2f);
            var d = b - a;
            var m = (a + b) * 0.5f;
            _batch.Image(new Rect(m.x - d.magnitude * 0.5f, m.y - wide * 0.5f, d.magnitude, wide), mid, c, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }

        // ---- the voyage

        float _popped;
        int _poppedAt = -1;
        /// <summary>This one has just been found.</summary>
        public void Popped(int planet) { _poppedAt = planet; _popped = 0f; }

        /// <summary>The planets of this system, small, in a corner: the ones he has been to in their own colours.</summary>
        public void Planets(Voyage v, System.Func<int, Color> tint, float alpha, float dt)
        {
            _popped += dt;
            int n = v.Stops.Count;
            for (int i = 0; i < n; i++)
            {
                float x = _w - 84f - (n - 1 - i) * 66f, y = 84f;
                bool found = v.Stops[i].Found;
                if (!found) { Mid(SpaceSheet.BallOff, x, y, 1f, alpha); continue; }
                float size = i == _poppedAt && _popped < 1.2f ? Mathf.Lerp(1.5f, 1f, Ease(_popped * 1.3f)) * Pop(_popped) : 1f;
                Mid(SpaceSheet.Ball, x, y, size, alpha, 0f, false, tint(i));
            }
        }

        /// <summary>One small person shows one thing: running on the spot, or the arms out.</summary>
        public void Do(bool fly, float x, float y, float time, float size, float alpha)
        {
            if (fly)
            {
                bool low = Mathf.Repeat(time, 1.5f) < 0.5f;
                Mid(low ? SpaceSheet.Low : SpaceSheet.Level, x, y - (low ? 0f : 7f), size, alpha);
                return;
            }
            float t = Mathf.Repeat(time * 2.6f, 2f);
            Mid(SpaceSheet.Run, x, y - 12f * Mathf.Abs(Mathf.Sin(t * Mathf.PI)), size, alpha, 0f, t >= 1f);
        }

        // ---- before

        public void Title(float time, float gone)
        {
            float x = Mathf.Max(430f, _w * 0.27f), out_ = Ease(gone);
            Mid(SpaceSheet.Logo, x - 900f * out_, 246f + 5f * Mathf.Sin(time * 1.6f), 1.04f * Pop(time * 0.9f), 1f - out_, 1.2f * Mathf.Sin(time * 1.1f));
        }

        /// <summary>One or two: ↑ ↓ change it.</summary>
        public void Pair(float x, float y, float time, float alpha)
        {
            float b = 4f * Mathf.Sin(time * 4f);
            Mid(SpaceSheet.Chevron, x, y - 44f - b, 0.42f, alpha, 90f);
            Mid(SpaceSheet.Chevron, x, y + 44f + b, 0.42f, alpha, -90f);
        }

        // ---- what's needed to go on (Vrapo!'s pictures)

        public void Gate(BodyInput input, float x, float y, float time, float size, float alpha = 1f)
        {
            var g = input != null ? input.Gestures : null;
            if (g != null) g.PlacementShownFrame = Time.frameCount;
            bool second = Mathf.Repeat(time, 1.1f) > 0.5f;
            switch (PlayerGate.State(input))
            {
                case GateState.NoService:
                    Mid(Application.isMobilePlatform ? SpaceSheet.Ok : SpaceSheet.Enter, x, y + (second ? 6f : 0f), size * (second ? 0.94f : 1f), alpha);
                    return;
                case GateState.NoPlayer:
                    Mid(second ? SpaceSheet.Come : SpaceSheet.Telly, x, y, size, alpha);
                    return;
                case GateState.Calibrating:
                    Still(x, y, size, g.CalibrationProgress, alpha);
                    return;
                default:
                    if (g != null && g.Placement.Blocks) Place(g.Placement.Issue, x, y, size, second, alpha);
                    else Mid(second ? SpaceSheet.Hands : SpaceSheet.Stand, x, y, size * (second ? 1.05f : 1f), alpha);
                    return;
            }
        }

        public void Slot(PlayerSlots.Slot s, float x, float y, float time, float size, float alpha = 1f)
        {
            bool second = Mathf.Repeat(time, 1.1f) > 0.5f;
            if (!s.Present) Mid(second ? SpaceSheet.Come : SpaceSheet.Telly, x, y, size, alpha);
            else if (!s.Calibrated) Still(x, y, size, s.CalibrationProgress, alpha);
            else if (s.Placement.Blocks) Place(s.Placement.Issue, x, y, size, second, alpha);
            else if (s.Ready) { Mid(SpaceSheet.Hands, x, y, size, alpha); Mid(SpaceSheet.StarBig, x + 78f * size, y - 92f * size, 0.55f * size, alpha, 8f * Mathf.Sin(time * 3f)); }
            else Mid(second ? SpaceSheet.Hands : SpaceSheet.Stand, x, y, size * (second ? 1.05f : 1f), alpha);
        }

        void Still(float x, float y, float size, float progress, float alpha)
        {
            Mid(SpaceSheet.Stand, x, y, size, alpha);
            const int beads = 12;
            for (int i = 0; i < beads; i++)
            {
                float a = i / (float)beads * Mathf.PI * 2f;
                bool on = i < progress * beads;
                Mid(on ? SpaceSheet.BeadOn : SpaceSheet.Bead, x + Mathf.Sin(a) * 138f * size, y + 6f - Mathf.Cos(a) * 138f * size, size * (on ? 0.95f : 0.7f), alpha);
            }
        }

        void Place(PlacementIssue issue, float x, float y, float size, bool second, float alpha)
        {
            switch (issue)
            {
                case PlacementIssue.StepBack: Mid(second ? SpaceSheet.Back : SpaceSheet.Come, x, y, size, alpha); break;
                case PlacementIssue.MoveLeft: Mid(second ? SpaceSheet.Step : SpaceSheet.Stand, x - (second ? 16f : 0f), y, size, alpha, 0f, true); break;
                case PlacementIssue.MoveRight: Mid(second ? SpaceSheet.Step : SpaceSheet.Stand, x + (second ? 16f : 0f), y, size, alpha); break;
            }
        }

        /// <summary>The whole screen covered (a cut from one planet to another).</summary>
        public void Cover(float alpha)
        {
            if (alpha <= 0.004f || _batch == null) return;
            var u = SpaceSheet.White.Uv;
            _batch.Image(new Rect(-10f, -10f, _w + 20f, 1100f), new Rect(u.x + u.width * 0.4f, u.y + u.height * 0.4f, u.width * 0.2f, u.height * 0.2f), new Color(0.93f, 0.97f, 1f, alpha));
        }

        /// <summary>A fine line between two halves.</summary>
        public void Halves()
        {
            Line(new Vector2(_w * 0.5f, 0f), new Vector2(_w * 0.5f, 1080f), 8f, new Color(0.23f, 0.15f, 0.28f, 1f));
        }
    }
}
