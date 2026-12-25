using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;

namespace MoveIt.Games.Runner
{
    /// <summary>
    /// Vrapo!'s screen (2026-12-23), one draw call (<see cref="HudBatch"/>, tools/vrapo/hud.py's sheet). No sentences: a small person shows
    /// what to do. While running there are two numbers, the eggs (they are what a bump costs) and the metres; nothing in the middle,
    /// where the next obstacle comes from.
    /// </summary>
    public sealed class RunnerHud
    {
        readonly HudBatch _batch;
        float _w = 1920f;

        struct Flyer { public Vector2 From; public float Age; }
        readonly List<Flyer> _flyers = new List<Flyer>();
        float _eggBump, _metreBump;
        public const float EggFlies = 0.42f;

        public RunnerHud(Texture sheet) { _batch = sheet != null ? new HudBatch(sheet, sheet) : null; }
        public void Dispose() => _batch?.Dispose();
        public void Clear() { _flyers.Clear(); _eggBump = _metreBump = 0f; }

        public void FlyEgg(Vector2 from) => _flyers.Add(new Flyer { From = from });
        public void BumpMetres() => _metreBump = 1f;

        public void Step(float dt)
        {
            _eggBump = Mathf.MoveTowards(_eggBump, 0f, dt * 5f);
            _metreBump = Mathf.MoveTowards(_metreBump, 0f, dt * 2.5f);
            for (int i = _flyers.Count - 1; i >= 0; i--)
            {
                var f = _flyers[i];
                f.Age += dt / EggFlies;
                if (f.Age >= 1f) { _flyers.RemoveAt(i); _eggBump = 1f; }
                else _flyers[i] = f;
            }
        }

        public void Begin(float width) { _w = width; _batch?.Clear(); }
        public void Draw(Matrix4x4 gui) => _batch?.Draw(gui);

        static Color White(float a) => new Color(1f, 1f, 1f, a);
        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        /// <summary>In with a spring: 0 .. a bit over 1 .. 1.</summary>
        public static float Pop(float t) => t <= 0f ? 0f : 1f - Mathf.Exp(-t * 11f) * Mathf.Cos(t * 17f);

        void Mid(in RunnerPicture p, float x, float y, float size, float alpha = 1f, float degrees = 0f, bool mirrored = false)
        {
            if (_batch == null || alpha <= 0.004f || size <= 0.01f) return;
            float w = p.W * size * (mirrored ? -1f : 1f), h = p.H * size;
            _batch.Image(new Rect(x - w * 0.5f, y - h * 0.5f, w, h), p.Uv, White(alpha), degrees);
        }

        // ---- numbers

        const float Overlap = 14f;      // the digits' dark edges run into each other

        static float Wide(int value, float size, bool metres)
        {
            float w = 0f;
            foreach (char c in value.ToString()) w += (RunnerSheet.Digits[c - '0'].W - Overlap) * size;
            return w + (metres ? (RunnerSheet.Metre.W + 4f) * size : Overlap * size);
        }

        /// <summary>A number whose left end is at x (y its middle); returns its right end.</summary>
        float Number(int value, float x, float y, float size, bool metres = false, float alpha = 1f)
        {
            foreach (char c in value.ToString())
            {
                var d = RunnerSheet.Digits[c - '0'];
                Mid(d, x + d.W * size * 0.5f, y, size, alpha);
                x += (d.W - Overlap) * size;
            }
            x += Overlap * size;
            if (!metres) return x;
            var m = RunnerSheet.Metre;
            Mid(m, x + (m.W * 0.5f - 6f) * size, y + (RunnerSheet.Digit0.H - m.H) * 0.5f * size, size, alpha);
            return x + m.W * size;
        }

        void NumberMid(int value, float x, float y, float size, bool metres, float alpha = 1f) => Number(value, x - Wide(value, size, metres) * 0.5f, y, size, metres, alpha);

        // ---- the run

        public void Run(int eggs, int metres, float alpha = 1f)
        {
            float b = 1f + 0.25f * _eggBump;
            Mid(RunnerSheet.Egg, 94f, 92f, 0.92f * b, alpha, 8f * _eggBump);
            Number(eggs, 144f, 94f, 0.66f * (1f + 0.12f * _eggBump), false, alpha);
            float s = 0.66f * (1f + 0.35f * Ease(_metreBump));
            Number(metres, _w - 52f - Wide(metres, s, true), 94f, s, true, alpha);
            foreach (var f in _flyers)
            {
                float e = Ease(f.Age);
                var p = Vector2.Lerp(f.From, new Vector2(94f, 92f), e) + new Vector2(0f, -110f * Mathf.Sin(f.Age * Mathf.PI));
                Mid(RunnerSheet.Egg, p.x, p.y, Mathf.Lerp(0.85f, 0.7f, e), alpha, e * 340f);
            }
        }

        /// <summary>The move the next thing wants, over it, until one has done it once: the person does it.</summary>
        public void Move(Rule rule, Vector2 at, float size, float time, bool toRight)
        {
            bool second = Mathf.Repeat(time, 0.9f) > 0.4f;
            switch (rule)
            {
                case Rule.Jump: Mid(second ? RunnerSheet.JumpHigh : RunnerSheet.JumpLow, at.x, at.y, size); break;
                case Rule.Duck: Mid(second ? RunnerSheet.Duck : RunnerSheet.Stand, at.x, at.y, size); break;
                case Rule.Dodge:
                    if (second) Mid(RunnerSheet.Step, at.x + (toRight ? 14f : -14f), at.y, size, 1f, 0f, !toRight);
                    else Mid(RunnerSheet.Stand, at.x, at.y, size);
                    break;
            }
        }

        public void Count(int n, float into)
        {
            // each number lands, stays, and is gone before the next
            float k = Pop(into * 1.1f), gone = Ease((into - 0.62f) / 0.16f);
            Mid(RunnerSheet.Digits[Mathf.Clamp(n, 0, 9)], _w * 0.5f, 380f, 2.3f * k * (1f + 0.25f * gone), 1f - gone);
        }

        // ---- before and after

        public void Title(float time, int best)
        {
            // the name upper left, Dino has the right half to himself
            float x = Mathf.Max(420f, _w * 0.29f);
            Mid(RunnerSheet.Logo, x, 250f + 5f * Mathf.Sin(time * 1.6f), 1.25f * Pop(time * 0.9f), 1f, 1.2f * Mathf.Sin(time * 1.1f));
            if (best > 0) Best(x, 440f, best, 0.5f, 1f);
        }

        void Best(float x, float y, int best, float size, float alpha)
        {
            float w = RunnerSheet.Flag.W * size * 1.15f + 10f + Wide(best, size, true);
            Mid(RunnerSheet.Flag, x - w * 0.5f + RunnerSheet.Flag.W * size * 0.57f, y - 4f, size * 1.15f, alpha);
            Number(best, x - w * 0.5f + RunnerSheet.Flag.W * size * 1.15f + 10f, y, size, true, alpha);
        }

        public void Results(float age, int metres, int best, bool record)
        {
            float x = Mathf.Max(430f, _w * 0.29f);
            // the metres run up to what they are
            int shown = Mathf.RoundToInt(metres * Ease((age - 0.25f) / 0.8f));
            float landed = Pop((age - 1.05f) * 1.2f);
            NumberMid(shown, x, 330f, 1.35f * (age < 1.05f ? 0.92f : Mathf.Lerp(1.12f, 1f, landed)), true, Ease((age - 0.1f) / 0.2f));
            if (record)
            {
                // the flag is yours: it is planted on the number, waving
                float p = Pop((age - 1.15f) * 1.1f);
                Mid(RunnerSheet.Flag, x, 170f, 1.35f * p, 1f, 4f * Mathf.Sin(age * 5f));
            }
            else if (best > 0) Best(x, 500f, best, 0.5f, Ease((age - 1.2f) / 0.3f));
        }

        /// <summary>
        /// What is needed to go on: come before the television, stand still while the beads fill, a step back or to a side, both hands up.
        /// </summary>
        public void Gate(BodyInput input, float x, float y, float time, float size = 1f)
        {
            var g = input != null ? input.Gestures : null;
            if (g != null) g.PlacementShownFrame = Time.frameCount;
            bool second = Mathf.Repeat(time, 1.1f) > 0.5f;
            switch (PlayerGate.State(input))
            {
                case GateState.NoService:
                    Mid(Application.isMobilePlatform ? RunnerSheet.Ok : RunnerSheet.Enter, x, y + (second ? 6f : 0f), size * (second ? 0.94f : 1f));
                    return;
                case GateState.NoPlayer:
                    Mid(second ? RunnerSheet.Come : RunnerSheet.Telly, x, y, size);
                    return;
                case GateState.Calibrating:
                    Mid(RunnerSheet.Stand, x, y, size);
                    const int beads = 12;
                    for (int i = 0; i < beads; i++)
                    {
                        float a = (i / (float)beads) * Mathf.PI * 2f;
                        bool on = i < g.CalibrationProgress * beads;
                        Mid(on ? RunnerSheet.BeadOn : RunnerSheet.Bead, x + Mathf.Sin(a) * 138f * size, y + 6f - Mathf.Cos(a) * 138f * size, size * (on ? 0.95f : 0.7f));
                    }
                    return;
                default:
                    if (g != null && g.Placement.Blocks) Place(g.Placement.Issue, x, y, size, second);
                    else Mid(second ? RunnerSheet.Hands : RunnerSheet.Stand, x, y, size * (second ? 1.05f : 1f));
                    return;
            }
        }

        void Place(PlacementIssue issue, float x, float y, float size, bool second)
        {
            switch (issue)
            {
                case PlacementIssue.StepBack: Mid(second ? RunnerSheet.Back : RunnerSheet.Come, x, y, size); break;
                case PlacementIssue.MoveLeft: Mid(second ? RunnerSheet.Step : RunnerSheet.Stand, x - (second ? 16f : 0f), y, size, 1f, 0f, true); break;
                case PlacementIssue.MoveRight: Mid(second ? RunnerSheet.Step : RunnerSheet.Stand, x + (second ? 16f : 0f), y, size); break;
            }
        }

        /// <summary>About to leave the picture while running: the same figures at the side one is leaving by.</summary>
        public void Edge(BodyInput input, float time)
        {
            if (input == null || input.UsingKeyboard || PlayerGate.State(input) != GateState.Ready) return;
            var g = input.Gestures;
            var check = g.InPlay;
            if (check.Issue is PlacementIssue.None or PlacementIssue.ComeCloser || g.Body == null) return;
            if (g.Body.SampleTime - check.IssueSince < (check.Issue == PlacementIssue.StepBack ? 0.6 : 0.25)) return;
            float x = check.Issue == PlacementIssue.MoveLeft ? _w - 190f : check.Issue == PlacementIssue.MoveRight ? 190f : _w * 0.5f;
            Place(check.Issue, x, 820f, 1.1f, Mathf.Repeat(time, 0.8f) > 0.35f);
        }
    }
}
