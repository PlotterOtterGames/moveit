using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Space
{
    /// <summary>
    /// The galaxy from outside, for whoever asks for it (OK on the remote) and at the very end: the spiral with its stars, the ones where he has found everything shining gold. That is the whole map: how much has
    /// been found, how much is still out there.
    /// </summary>
    public sealed class GalaxyMap
    {
        public const float Seconds = 5.6f;
        const float Size = 60f;
        readonly Galaxy _galaxy;
        readonly List<(Vector3 at, float size, Color colour)> _dust = new List<(Vector3, float, Color)>();
        readonly Quaternion _tilt = Quaternion.Euler(-52f, 0f, 0f);
        int _from, _to;
        float _age;

        public GalaxyMap(Galaxy galaxy)
        {
            _galaxy = galaxy;
            var rng = new System.Random(5);
            float R() => (float)rng.NextDouble();
            for (int i = 0; i < 560; i++)
            {
                // along both arms, thicker toward the heart
                float t = Mathf.Pow(R(), 1.3f), radius = 0.05f + 0.95f * t, angle = i % 2 * Mathf.PI + (radius - 0.16f) / 0.8f * 4.2f + (R() + R() + R() - 1.5f) * (0.75f - 0.25f * t);
                var p = new Vector3(Mathf.Cos(angle) * radius, (R() - 0.5f) * 0.10f * (1f - t), Mathf.Sin(angle) * radius) * Size;
                var c = Color.Lerp(new Color(1f, 0.80f, 0.62f), new Color(0.46f, 0.58f, 1f), Mathf.Clamp01(radius * 1.5f));
                c.a = 0.10f + 0.16f * R();
                _dust.Add((p, 3f + 8f * R() * R(), c));
            }
        }

        public void Begin(int from, int to) { _from = from; _to = to; _age = 0f; }
        float Turn => 70f + _age * 2.2f;
        public bool Over => _age >= Seconds;

        Vector3 At(int i, float turn) { var m = _galaxy.All[i].Map; return _tilt * (Quaternion.Euler(0f, turn, 0f) * new Vector3(m.x, 0f, m.y) * Size); }

        public void Step(float dt, Camera cam)
        {
            _age += dt;
            // near, where he has been and where he goes; then back, till all of it is there
            float k = Mathf.Clamp01((_age - 2.3f) / 2.2f);
            k = k * k * (3f - 2f * k);
            var a = At(_from, Turn);
            var near = _to >= 0 ? (a + At(_to, Turn)) * 0.5f : a;
            var at = Vector3.Lerp(near, Vector3.zero, k);
            cam.transform.SetPositionAndRotation(at + new Vector3(0f, 0f, -Mathf.Lerp(32f, 104f, k)), Quaternion.identity);
            cam.fieldOfView = 50f;
        }

        public void Draw(SpaceFx fx, GalaxyProgress progress)
        {
            float turn = Turn, show = Mathf.Clamp01(_age * 1.6f);
            var spin = _tilt * Quaternion.Euler(0f, turn, 0f);
            fx.Face(SpaceFx.Shape.Soft, Vector3.zero, 58f, new Color(1f, 0.72f, 0.55f, 0.40f * show), true);
            fx.Face(SpaceFx.Shape.Soft, Vector3.zero, 24f, new Color(1f, 0.92f, 0.78f, 0.6f * show), true);
            foreach (var d in _dust) { var c = d.colour; c.a *= show; fx.Face(SpaceFx.Shape.Soft, spin * d.at, d.size, c, true); }
            foreach (var s in _galaxy.All)
            {
                int n = progress.Of(s);
                bool whole = n == s.Planets.Count;
                var at = At(s.Id, turn);
                if (whole || s.Id == _from) { fx.Face(SpaceFx.Shape.Soft, at, 7f, new Color(1f, 0.74f, 0.30f, 0.55f * show), true); fx.Face(SpaceFx.Shape.Star, at, 3.3f, new Color(1f, 0.84f, 0.38f, show), false, 0.2f * Mathf.Sin(_age * 2f + s.Id)); }
                else fx.Face(SpaceFx.Shape.Soft, at, n > 0 ? 3.4f : 2.5f, new Color(0.86f, 0.92f, 1f, (n > 0 ? 1f : 0.75f) * show), true);
            }
            if (_to < 0) return;
            float go = Mathf.Clamp01((_age - 0.7f) / 1.7f);
            go = go * go * (3f - 2f * go);
            Vector3 a = At(_from, turn), b = At(_to, turn), up = _tilt * Vector3.up * (0.28f * (b - a).magnitude);
            Vector3 On(float t) => Vector3.Lerp(a, b, t) + up * (4f * t * (1f - t));
            const int steps = 14;
            for (int i = 0; i < steps; i++)
            {
                float t0 = go * i / steps, t1 = go * (i + 1) / steps;
                fx.Beam(On(t0), On(t1), 1.1f, new Color(1f, 0.90f, 0.62f, 0.9f), new Color(1f, 0.90f, 0.62f, 0.9f), true);
            }
            if (go > 0f && go < 1f) { fx.Face(SpaceFx.Shape.Soft, On(go), 9f, new Color(1f, 0.9f, 0.7f, 0.9f), true); fx.Face(SpaceFx.Shape.Star, On(go), 3.4f, Color.white, false, _age * 6f); }
            if (go >= 1f) { float r = Mathf.Repeat(_age * 1.3f, 1f); fx.Face(SpaceFx.Shape.Ring, b, 4f + 7f * r, new Color(1f, 0.94f, 0.8f, 1f - r), true); }
        }
    }
}
