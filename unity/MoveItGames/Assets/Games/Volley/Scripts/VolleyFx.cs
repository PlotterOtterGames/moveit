using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Volley
{
    /// <summary>
    /// What flies about: sand under running feet and where the ball comes down (it leaves its mark), a short white burst where a hand meets the ball, the streak behind a
    /// smash, paper for whoever wins; and the ball's own shade on the sand right under it, which is how one sees where it is. All of it coloured triangles in one mesh made
    /// anew every frame: one draw. Its clock is the match's: a slow moment holds it in the air.
    /// </summary>
    public sealed class VolleyFx
    {
        enum Shape { Puff, Grain, Ring, Ray, Paper, Mark }

        struct Bit
        {
            public Shape Shape;
            public Vector3 At, Go;
            public float Age, Life, Size, Angle, Pull;
            public Color Colour;
            public int Seed;
        }

        readonly Mesh _mesh;
        readonly Renderer _renderer;
        readonly List<Vector3> _at = new List<Vector3>(2048);
        readonly List<Color32> _colours = new List<Color32>(2048);
        readonly List<Vector2> _glow = new List<Vector2>(2048);
        readonly List<ushort> _corners = new List<ushort>(4096);
        readonly List<Bit> _bits = new List<Bit>(256);
        readonly List<(Vector3 at, float age)> _way = new List<(Vector3, float)>(24);
        float _streak, _streakTo;
        Color _streakColour = Color.white;
        int _seed;
        Vector3 _right, _up, _eye;

        static readonly Color Sand = new Color(0.98f, 0.86f, 0.64f), SandDark = new Color(0.80f, 0.62f, 0.42f);

        public VolleyFx(Transform parent, Material material)
        {
            _mesh = new Mesh { name = "Effects", indexFormat = IndexFormat.UInt16 };
            _mesh.MarkDynamic();
            var go = new GameObject("Effects");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = material;
            VolleyKit.Plain(_renderer);
        }

        public void Destroy() => Object.Destroy(_mesh);
        public void Clear() { _bits.Clear(); _way.Clear(); _streak = _streakTo = 0f; }
        public int Flying => _bits.Count;

        static float R(float a, float b) => Random.Range(a, b);
        void Add(Shape shape, Vector3 at, Vector3 go, float life, float size, Color colour, float angle = 0f, float pull = 0f, float wait = 0f) =>
            _bits.Add(new Bit { Shape = shape, At = at, Go = go, Life = life, Size = size, Colour = colour, Angle = angle, Pull = pull, Age = -wait, Seed = ++_seed });

        // ---- what happens (places as drawn)

        /// <summary>A hand meets the ball: a few short rays, more of it for a hard one.</summary>
        public void Touch(Vector3 at, float hard)
        {
            if (hard < 0.3f) return;
            Add(Shape.Ring, at, Vector3.zero, 0.18f + 0.08f * hard, 0.30f + 0.34f * hard, Color.white);
            int n = 7;
            for (int i = 0; i < n; i++) Add(Shape.Ray, at, Vector3.zero, 0.13f + 0.07f * hard, 0.24f + 0.26f * hard, Color.white, 360f / n * i + R(-14f, 14f));
        }

        /// <summary>The ball comes down in the sand.</summary>
        public void Land(Vector3 at, Vector3 velocity)
        {
            at.y = 0f;
            float hard = Mathf.InverseLerp(2f, 16f, velocity.magnitude);
            var on = new Vector3(velocity.x, 0f, velocity.z) * 0.10f;
            Add(Shape.Mark, at + Vector3.up * 0.018f, Vector3.zero, 14f, 0.20f + 0.08f * hard, SandDark);
            int n = 8 + Mathf.RoundToInt(14f * hard);
            for (int i = 0; i < n; i++)
            {
                float a = 6.283f * i / n + R(-0.2f, 0.2f), s = R(0.5f, 1.3f) * (0.7f + 1.1f * hard);
                Add(Shape.Grain, at + Vector3.up * 0.04f, new Vector3(Mathf.Cos(a) * s, R(1.3f, 3.0f) * (0.6f + 0.7f * hard), Mathf.Sin(a) * s) + on, R(0.35f, 0.6f), R(0.014f, 0.030f), i % 3 == 0 ? SandDark : Sand, pull: 9f);
            }
            for (int i = 0; i < 6; i++)
            {
                float a = 6.283f * i / 6 + R(-0.4f, 0.4f);
                Add(Shape.Puff, at + Vector3.up * 0.05f, new Vector3(Mathf.Cos(a), R(0.35f, 0.8f), Mathf.Sin(a)) * R(0.4f, 0.9f) + on * 0.6f, R(0.35f, 0.6f), R(0.09f, 0.16f) * (0.7f + 0.6f * hard), Sand);
            }
        }

        /// <summary>Feet dig in, a jump lands, a dive slides.</summary>
        public void Kick(Vector3 at, Vector3 way, float much)
        {
            at.y = 0.02f;
            int n = 3 + Mathf.RoundToInt(6f * much);
            for (int i = 0; i < n; i++)
                Add(Shape.Grain, at + new Vector3(R(-0.1f, 0.1f), 0f, R(-0.1f, 0.1f)), way * R(0.3f, 0.9f) + new Vector3(R(-0.7f, 0.7f), R(0.7f, 1.7f), R(-0.7f, 0.7f)) * (0.5f + 0.6f * much), R(0.25f, 0.5f), R(0.011f, 0.022f), i % 2 == 0 ? SandDark : Sand, pull: 9f);
            for (int i = 0; i < 1 + n / 3; i++)
                Add(Shape.Puff, at + new Vector3(R(-0.12f, 0.12f), 0.03f, R(-0.12f, 0.12f)), way * R(0.1f, 0.4f) + new Vector3(R(-0.4f, 0.4f), R(0.15f, 0.4f), R(-0.4f, 0.4f)), R(0.3f, 0.5f), R(0.05f, 0.10f) * (0.7f + 0.5f * much), Sand);
        }

        static readonly Color[] Papers = { new Color(0.95f, 0.34f, 0.29f), new Color(1f, 0.76f, 0.20f), new Color(0.20f, 0.52f, 0.92f), new Color(0.20f, 0.72f, 0.66f), Color.white };
        public void Confetti(Vector3 middle, float wide, int count)
        {
            for (int i = 0; i < count; i++)
                Add(Shape.Paper, middle + new Vector3(R(-wide, wide), R(0f, 2.2f), R(-wide, wide) * 0.6f), new Vector3(R(-0.4f, 0.4f), R(-0.95f, -0.5f), R(-0.4f, 0.4f)), R(3f, 5f), R(0.028f, 0.050f), Papers[i % Papers.Length], R(0f, 360f));
        }

        /// <summary>From here on the ball leaves a streak (a smash 1, nothing 0).</summary>
        public void Streak(float much, Color colour) { _streakTo = much; _streakColour = colour; }

        // ---- drawn

        public void Step(float dt, Vector3? ball, Camera camera)
        {
            var t = camera.transform;
            _eye = t.position; _right = t.right; _up = t.up;
            _streak = Mathf.MoveTowards(_streak, _streakTo, dt * (_streakTo > _streak ? 20f : 4f));
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                b.Age += dt;
                if (b.Age >= b.Life) { _bits.RemoveAt(i); continue; }
                if (b.Age > 0f)
                {
                    b.Go.y -= b.Pull * dt;
                    if (b.Shape == Shape.Puff) b.Go *= Mathf.Exp(-dt * 3.2f);
                    b.At += b.Go * dt;
                    if (b.Shape == Shape.Grain && b.At.y < 0.012f) { b.At.y = 0.012f; b.Go = Vector3.zero; b.Pull = 0f; }
                    if (b.Shape == Shape.Paper && b.At.y < 0.02f) { b.At.y = 0.02f; b.Go = Vector3.zero; }
                }
                _bits[i] = b;
            }
            for (int i = _way.Count - 1; i >= 0; i--)
            {
                var w = _way[i];
                w.age += dt;
                if (w.age > StreakSeconds) _way.RemoveAt(i); else _way[i] = w;
            }
            if (ball.HasValue && (_way.Count == 0 || (ball.Value - _way[_way.Count - 1].at).sqrMagnitude > 0.0004f))
            {
                if (_way.Count > 0 && (ball.Value - _way[_way.Count - 1].at).sqrMagnitude > 9f) _way.Clear();
                _way.Add((ball.Value, 0f));
            }
            _at.Clear(); _colours.Clear(); _glow.Clear(); _corners.Clear();
            if (ball.HasValue) Shade(ball.Value);
            foreach (var b in _bits) if (b.Shape == Shape.Mark) Draw(b);
            if (_streak > 0.02f) Ribbon();
            foreach (var b in _bits) if (b.Shape != Shape.Mark && b.Age >= 0f && _at.Count < 60000) Draw(b);
            bool any = _corners.Count > 0;
            if (_renderer.enabled != any) _renderer.enabled = any;
            if (!any) return;
            _mesh.Clear();
            _mesh.SetVertices(_at);
            _mesh.SetColors(_colours);
            _mesh.SetUVs(0, _glow);
            _mesh.SetTriangles(_corners, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
        }
        const float StreakSeconds = 0.16f;

        int Corner(Vector3 at, Color c, float alpha, float glow = 0f)
        {
            c.a = Mathf.Clamp01(alpha);
            _at.Add(at); _colours.Add(c); _glow.Add(new Vector2(glow, 0f));
            return _at.Count - 1;
        }
        void Tri(int a, int b, int c) { _corners.Add((ushort)a); _corners.Add((ushort)b); _corners.Add((ushort)c); }
        void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        /// <summary>Right under the ball: small and dark when it's low, wide and faint when it's high.</summary>
        void Shade(Vector3 ball)
        {
            if (ball.y < 0f || Mathf.Abs(ball.z) > 14f) return;
            float high = Mathf.Clamp01(ball.y / 4.5f), r = VolleyBall.Radius * Mathf.Lerp(1.05f, 1.9f, high), a = Mathf.Lerp(0.62f, 0.30f, high);
            Disc(new Vector3(ball.x, 0.024f, ball.z), Vector3.right, Vector3.forward, r, new Color(0.30f, 0.20f, 0.26f), a, 0.62f, 20);
        }

        void Disc(Vector3 at, Vector3 x, Vector3 y, float r, Color c, float a, float solid, int n)
        {
            int m = Corner(at, c, a), first = _at.Count;
            for (int i = 0; i < n; i++)
            {
                float q = 6.2832f * i / n;
                var d = (x * Mathf.Cos(q) + y * Mathf.Sin(q)) * r;
                Corner(at + d * solid, c, a); Corner(at + d, c, 0f);
            }
            for (int i = 0; i < n; i++)
            {
                int p = first + 2 * i, q = first + 2 * ((i + 1) % n);
                Tri(m, p, q); Quad(p, p + 1, q + 1, q);
            }
        }

        void Ribbon()
        {
            int last = -1;
            for (int i = 0; i < _way.Count; i++)
            {
                var (at, age) = _way[i];
                var d = i + 1 < _way.Count ? _way[i + 1].at - at : i > 0 ? at - _way[i - 1].at : Vector3.right;
                var side = Vector3.Cross(d, _eye - at).normalized;
                float left = 1f - age / StreakSeconds, w = VolleyBall.Radius * 0.92f * (0.35f + 0.65f * left), a = 0.62f * left * _streak;
                int row = Corner(at + side * w, _streakColour, 0f, 0.3f);
                Corner(at + side * w * 0.55f, _streakColour, a, 0.3f); Corner(at - side * w * 0.55f, _streakColour, a, 0.3f); Corner(at - side * w, _streakColour, 0f, 0.3f);
                if (last >= 0) for (int q = 0; q < 3; q++) Quad(last + q, last + q + 1, row + q + 1, row + q);
                last = row;
            }
        }

        static float H(int seed, int k) => Mathf.Repeat(Mathf.Sin(seed * 12.9898f + k * 78.233f) * 43758.5453f, 1f);

        void Draw(in Bit b)
        {
            float t = Mathf.Clamp01(b.Age / b.Life), left = 1f - t;
            switch (b.Shape)
            {
                case Shape.Puff:
                    Disc(b.At, _right, _up, b.Size * (0.6f + 0.9f * Mathf.Sqrt(t)), b.Colour, 0.55f * Mathf.Min(1f, left * 1.6f), 0.35f, 10);
                    break;
                case Shape.Grain:
                {
                    float r = b.Size, a = Mathf.Min(1f, left * 3f);
                    Quad(Corner(b.At + _right * r, b.Colour, a), Corner(b.At + _up * r, b.Colour, a), Corner(b.At - _right * r, b.Colour, a), Corner(b.At - _up * r, b.Colour, a));
                    break;
                }
                case Shape.Mark:
                    // a dent: its near rim in shade, its far one in the sun
                    Disc(b.At, Vector3.right, Vector3.forward, b.Size, b.Colour, 0.42f * Mathf.Min(1f, left * 4f), 0.45f, 16);
                    Disc(b.At + new Vector3(0.05f, 0.002f, 0.06f), Vector3.right, Vector3.forward, b.Size * 0.62f, new Color(1f, 0.92f, 0.74f), 0.40f * Mathf.Min(1f, left * 4f), 0.30f, 12);
                    break;
                case Shape.Ring:
                {
                    float r = b.Size * (0.45f + 0.55f * (1f - left * left)), w = b.Size * 0.13f * left;
                    int first = _at.Count;
                    const int n = 22;
                    for (int i = 0; i < n; i++)
                    {
                        float q = 6.2832f * i / n;
                        var d = _right * Mathf.Cos(q) + _up * Mathf.Sin(q);
                        Corner(b.At + d * (r - w), b.Colour, 0f, 0.2f); Corner(b.At + d * r, b.Colour, 0.85f * left, 0.2f); Corner(b.At + d * (r + w * 0.4f), b.Colour, 0f, 0.2f);
                    }
                    for (int i = 0; i < n; i++)
                    {
                        int p = first + i * 3, q = first + (i + 1) % n * 3;
                        Quad(p, p + 1, q + 1, q); Quad(p + 1, p + 2, q + 2, q + 1);
                    }
                    break;
                }
                case Shape.Ray:
                {
                    float a = b.Angle * Mathf.Deg2Rad, r0 = b.Size * (0.7f + 0.8f * t), r1 = r0 + b.Size * (0.75f - 0.4f * t) * (0.6f + 0.6f * H(b.Seed, 1));
                    var d = _right * Mathf.Cos(a) + _up * Mathf.Sin(a);
                    var s = (_up * Mathf.Cos(a) - _right * Mathf.Sin(a)) * (b.Size * 0.085f * left);
                    int p = Corner(b.At + d * Mathf.Lerp(r0, r1, 0.35f) + s, b.Colour, left, 0.2f), q = Corner(b.At + d * Mathf.Lerp(r0, r1, 0.35f) - s, b.Colour, left, 0.2f);
                    int near = Corner(b.At + d * r0, b.Colour, left, 0.2f), tip = Corner(b.At + d * r1, b.Colour, left, 0.2f);
                    Tri(p, tip, q); Tri(p, q, near);
                    break;
                }
                case Shape.Paper:
                {
                    bool lies = b.At.y <= 0.021f;
                    float spin = lies ? b.Seed * 40f : b.Angle + b.Age * (200f + 260f * H(b.Seed, 1));
                    var q = lies ? Quaternion.Euler(90f, spin, 0f) : Quaternion.Euler(spin, spin * 0.7f, spin * 0.3f);
                    var x = q * Vector3.right * b.Size;
                    var y = q * Vector3.up * (b.Size * 0.62f);
                    float a = Mathf.Min(1f, left * 4f), l = lies ? 0.92f : 0.74f + 0.26f * Mathf.Abs((q * Vector3.forward).y);
                    var c = b.Colour * l;
                    var at = b.At + (lies ? Vector3.zero : _right * (0.12f * Mathf.Sin(b.Age * 3f + b.Seed)));
                    Quad(Corner(at - x - y, c, a), Corner(at + x - y, c, a), Corner(at + x + y, c, a), Corner(at - x + y, c, a));
                    break;
                }
            }
        }
    }
}
