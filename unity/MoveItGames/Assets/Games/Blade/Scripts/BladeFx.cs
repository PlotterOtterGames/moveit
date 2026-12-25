using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Blade
{
    /// <summary>
    /// Dueli!'s effects, after Wii's Swordplay (filmed in Dolphin on 2026-12-22: docs/wii-sword.md): the fan of light a cut leaves in
    /// its sword's colour, the burst of a hit (yours pale blue, theirs pink) with its ring, pale curved sparks off a guard, bits of turf, and
    /// cherry petals: a few always on the wind, many when a tree is run into. All of it coloured triangles in one mesh made anew every frame: one draw. Its clock is
    /// the duel's, so a slow moment holds it in the air. (The lines in from the edges when you are hit: BladeHud.)
    /// </summary>
    public sealed class BladeFx
    {
        enum Shape { Star, Ring, Streak, Spark, Arc, Drop, Puff, Petal, Line, Glint }

        struct Bit
        {
            public Shape Shape;
            public Vector3 At, Go;
            public float Age, Life, Size, Angle, Length, Pull;
            public Color Colour;
            public int Seed;
        }

        struct Edge { public Vector3 Near, Tip; public float Age, Strength; }

        sealed class Trail { public readonly List<Edge> Edges = new List<Edge>(32); public Color Colour; public Vector3 LastTip; public bool Has; }

        sealed class Layer
        {
            public readonly Mesh Mesh = new Mesh { indexFormat = IndexFormat.UInt16 };
            public readonly List<Vector3> At = new List<Vector3>(2048);
            public readonly List<Color32> Colours = new List<Color32>(2048);
            public readonly List<Vector2> Glow = new List<Vector2>(2048);
            public readonly List<ushort> Corners = new List<ushort>(4096);
            public Renderer Renderer;

            public void Clear() { At.Clear(); Colours.Clear(); Glow.Clear(); Corners.Clear(); }
            public int Add(Vector3 at, Color c, float alpha, float glow)
            {
                c.a = Mathf.Clamp01(alpha);
                At.Add(at); Colours.Add(c); Glow.Add(new Vector2(glow, 0f));
                return At.Count - 1;
            }
            public void Tri(int a, int b, int c) { Corners.Add((ushort)a); Corners.Add((ushort)b); Corners.Add((ushort)c); }
            public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }
            public void Upload()
            {
                bool any = Corners.Count > 0;
                if (Renderer.enabled != any) Renderer.enabled = any;
                if (!any) return;
                Mesh.Clear();
                Mesh.SetVertices(At);
                Mesh.SetColors(Colours);
                Mesh.SetUVs(0, Glow);
                Mesh.SetTriangles(Corners, 0, false);
                Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
            }
        }

        readonly List<Bit> _bits = new List<Bit>(256);
        readonly Trail[] _trails;
        readonly Layer _world;
        int _seed;
        Vector3 _right, _up, _eye;

        public int Flying => _bits.Count;

        public static readonly Color Yours = new Color(1f, 0.97f, 0.88f), Theirs = new Color(1f, 0.56f, 0.62f), Pale = new Color(1f, 0.95f, 0.62f), Gold = new Color(1f, 0.80f, 0.24f);

        public BladeFx(Transform parent, Material world, int swords = 2)
        {
            _world = NewLayer("Effects", parent, world);
            _trails = new Trail[swords];
            for (int i = 0; i < swords; i++) _trails[i] = new Trail();
        }

        static Layer NewLayer(string name, Transform parent, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var layer = new Layer();
            layer.Mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = layer.Mesh;
            layer.Renderer = go.AddComponent<MeshRenderer>();
            layer.Renderer.sharedMaterial = material;
            BladeKit.Plain(layer.Renderer);
            return layer;
        }

        public void Destroy() { Object.Destroy(_world.Mesh); }

        public void Clear()
        {
            _bits.Clear();
            foreach (var t in _trails) { t.Edges.Clear(); t.Has = false; }
        }

        static float R(float a, float b) => Random.Range(a, b);
        static Vector3 Any() => Random.onUnitSphere;
        void Add(Shape shape, Vector3 at, Vector3 go, float life, float size, Color colour, float angle = 0f, float length = 0f, float pull = 0f, float wait = 0f) =>
            _bits.Add(new Bit { Shape = shape, At = at, Go = go, Life = life, Size = size, Colour = colour, Angle = angle, Length = length, Pull = pull, Age = -wait, Seed = ++_seed });

        // ---- what happens

        /// <summary>A cut lands at <paramref name="at"/>, its way over the screen's right and up <paramref name="way"/> (world).</summary>
        public void Hit(Vector3 at, Vector3 way, int cls, bool counter, Color colour)
        {
            float big = cls == 3 ? 1f : cls == 2 ? 0.72f : 0.48f;
            way = way.normalized;
            // the cut itself, one white stroke right across, and petals thrown the way it went
            Add(Shape.Line, at, way, 0.17f + 0.07f * big, 0.040f + 0.040f * big, Color.white, 0f, 0.9f + 1.0f * big);
            Add(Shape.Star, at, Vector3.zero, 0.12f + 0.04f * big, 0.16f + 0.24f * big, Color.white, R(0f, 60f));
            if (cls == 3 || counter) Add(Shape.Ring, at, Vector3.zero, 0.28f + 0.08f * big, 0.45f + 0.60f * big, counter ? Gold : colour);
            int n = 3 + Mathf.RoundToInt(5f * big);
            for (int i = 0; i < n; i++)
            {
                var d = (way * R(0.5f, 1.5f) + Any() * 0.6f).normalized;
                Add(Shape.Streak, at + d * 0.10f, d * R(2.4f, 5.6f) * (0.6f + big), R(0.14f, 0.26f), 0.022f + 0.016f * big, i % 2 == 0 ? Color.white : colour);
            }
            for (int i = 0; i < 2 * n; i++)
                Add(Shape.Petal, at + Any() * 0.08f, (way * R(0.4f, 2.2f) + Any() * 0.9f + Vector3.up * R(0.3f, 1.1f)) * (0.7f + big), R(1.1f, 2.2f), R(0.028f, 0.048f), Petals[i % Petals.Length], R(0f, 360f));
        }

        /// <summary>A guard stops a cut: a small yellow star and pale sparks curving away along the blade.</summary>
        public void Block(Vector3 at, Vector3 along)
        {
            Add(Shape.Star, at, Vector3.zero, 0.17f, 0.40f, Pale, R(0f, 60f));
            Add(Shape.Star, at, Vector3.zero, 0.10f, 0.24f, Color.white, R(0f, 60f));
            for (int i = 0; i < 11; i++)
            {
                float s = i % 2 == 0 ? 1f : -1f;
                var d = (along * s * R(0.4f, 1.3f) + Any() * 0.6f).normalized;
                Add(Shape.Arc, at, d * R(1.6f, 3.8f), R(0.22f, 0.42f), R(0.013f, 0.024f), i % 3 == 0 ? Color.white : Pale, R(-260f, 260f), 0f, 3.5f);
            }
        }

        /// <summary>Two blades meet.</summary>
        public void Clash(Vector3 at, Vector3 along)
        {
            Block(at, along);
            Block(at, Vector3.Cross(along, _right).normalized);
            Add(Shape.Ring, at, Vector3.zero, 0.28f, 0.95f, Color.white);
        }

        /// <summary>A thing is cut along <paramref name="way"/>: a line of light, its drops.</summary>
        public void Slice(Vector3 at, Vector3 way, float size, Color drops)
        {
            Add(Shape.Line, at, way.normalized, 0.24f, 0.05f, Color.white, 0f, size * 3.4f);
            Add(Shape.Glint, at + way.normalized * size * 1.1f, Vector3.zero, 0.28f, 0.34f, Color.white);
            for (int i = 0; i < 16; i++)
                Add(Shape.Drop, at + Any() * size * 0.25f, (way.normalized * R(0.2f, 1.8f) + Any() * 0.9f + Vector3.up * R(0.5f, 1.8f)) * R(0.9f, 1.9f), R(0.45f, 0.8f), R(0.016f, 0.034f), i % 4 == 0 ? Color.white : drops, pull: 9f);
        }

        /// <summary>Something heavy comes down on the grass: bits of it, a few petals that lay there.</summary>
        public void Turf(Vector3 at, float much)
        {
            int n = 2 + Mathf.RoundToInt(9f * much);
            for (int i = 0; i < n; i++)
                Add(Shape.Drop, at + Vector3.up * 0.03f, new Vector3(R(-1f, 1f), R(1.1f, 2.4f), R(-1f, 1f)) * (0.6f + 0.6f * much), R(0.25f, 0.5f), R(0.010f, 0.019f), i % 3 == 0 ? new Color(0.80f, 0.70f, 0.45f) : new Color(0.55f, 0.70f, 0.30f), pull: 8f);
            for (int i = 0; i < Mathf.RoundToInt(5f * much); i++) Petal(at + new Vector3(R(-0.3f, 0.3f), 0.05f, R(-0.3f, 0.3f)), new Vector3(0f, R(0.7f, 1.5f), 0f), 0f);
        }

        /// <summary>Petals come down out of a tree's crown.</summary>
        public void Shower(Vector3 crown, int count)
        {
            for (int i = 0; i < count && _bits.Count < 420; i++)
            {
                float a = R(0f, 6.28f), r = 2.3f * Mathf.Sqrt(Random.value);
                Petal(crown + new Vector3(Mathf.Cos(a) * r, R(-0.75f, 0.1f), Mathf.Sin(a) * r), Vector3.zero, count > 4 ? R(0f, 0.7f) : 0f);
            }
        }

        static readonly Color[] Petals = { BladeLooks.Petal, BladeLooks.PetalPale, BladeLooks.Petal, BladeLooks.PetalDeep };
        void Petal(Vector3 at, Vector3 go, float wait) => Add(Shape.Petal, at, go, R(3.6f, 5.6f), R(0.032f, 0.052f), Petals[_seed % Petals.Length], R(0f, 360f), 0f, 0f, wait);

        public void Dust(Vector3 at, float much, Color? colour = null)
        {
            int n = 2 + Mathf.RoundToInt(5f * much);
            for (int i = 0; i < n; i++)
            {
                float a = R(0f, 6.28f);
                Add(Shape.Puff, at + Vector3.up * 0.03f, new Vector3(Mathf.Cos(a), R(0.2f, 0.6f), Mathf.Sin(a)) * R(0.25f, 0.8f) * (0.6f + much), R(0.25f, 0.5f), R(0.04f, 0.09f) * (0.6f + much), colour ?? new Color(0.88f, 0.90f, 0.94f), pull: 0.5f);
            }
        }

        public void Glint(Vector3 at, float size, Color colour) => Add(Shape.Glint, at, Vector3.zero, 0.30f, size, colour);

        // ---- the swords' light

        /// <summary>Sword <paramref name="i"/> is here now; <paramref name="show"/>: how much of its light it leaves (a cut 1).</summary>
        public void Sword(int i, Vector3 hilt, Vector3 tip, Color colour, float show, float dt)
        {
            var t = _trails[i];
            t.Colour = colour;
            for (int k = t.Edges.Count - 1; k >= 0; k--)
            {
                var e = t.Edges[k];
                e.Age += dt;
                if (e.Age > TrailLife) t.Edges.RemoveAt(k); else t.Edges[k] = e;
            }
            if (dt <= 0f) return;
            float speed = t.Has ? Vector3.Distance(tip, t.LastTip) / dt : 0f;
            t.LastTip = tip;
            t.Has = true;
            float s = Mathf.Max(show, 0.0f) * Mathf.InverseLerp(2.2f, 8f, speed);
            t.Edges.Add(new Edge { Near = Vector3.Lerp(hilt, tip, 0.18f), Tip = tip, Strength = s });
        }
        const float TrailLife = 0.16f;

        // ---- drawn

        /// <summary>How much of the wind's petals is in the air (0..1).</summary>
        public float Windy = 1f;
        float _clock;

        public void Step(float dt, Camera camera)
        {
            _clock += dt;
            _eye = camera.transform.position;
            _right = camera.transform.right;
            _up = camera.transform.up;
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                b.Age += dt;
                if (b.Age >= b.Life) { _bits.RemoveAt(i); continue; }
                if (b.Age > 0f)
                {
                    b.Go.y -= b.Pull * dt;
                    if (b.Shape == Shape.Arc) b.Go = Quaternion.AngleAxis(b.Angle * dt, _eye - b.At) * b.Go;
                    if (b.Shape is Shape.Streak or Shape.Puff or Shape.Arc) b.Go *= Mathf.Exp(-dt * (b.Shape == Shape.Streak ? 5f : 1.6f));
                    if (b.Shape == Shape.Petal) Fall(ref b, dt);
                    else if (b.Shape != Shape.Line) b.At += b.Go * dt;
                }
                _bits[i] = b;
            }
            _world.Clear();
            foreach (var t in _trails) Fan(t);
            foreach (var b in _bits) if (b.Age >= 0f && _world.At.Count < 60000) Draw(b);
            OnTheWind(camera);
            _world.Upload();
        }

        void Fan(Trail t)
        {
            var core = Color.Lerp(t.Colour, Color.white, 0.55f);
            for (int k = 1; k < t.Edges.Count; k++)
            {
                var a = t.Edges[k - 1];
                var b = t.Edges[k];
                float sa = a.Strength * (1f - a.Age / TrailLife), sb = b.Strength * (1f - b.Age / TrailLife);
                if (sa <= 0.01f && sb <= 0.01f) continue;
                // round between two pictures: the blade turns, it doesn't slide
                Vector3 da = a.Tip - a.Near, db = b.Tip - b.Near;
                int n = Mathf.Clamp(Mathf.CeilToInt(Vector3.Angle(da, db) / 7f), 1, 14);
                int last = -1;
                for (int i = 0; i <= n; i++)
                {
                    float u = (float)i / n, s = Mathf.Lerp(sa, sb, u);
                    var near = Vector3.Lerp(a.Near, b.Near, u);
                    var d = Vector3.Slerp(da, db, u);
                    s *= s;
                    int row = _world.Add(near, t.Colour, 0f, 0.35f);
                    _world.Add(near + d * 0.55f, t.Colour, s * 0.42f, 0.35f);
                    _world.Add(near + d * 0.90f, core, s * 0.80f, 0.45f);
                    _world.Add(near + d, core, 0f, 0.45f);
                    if (last >= 0)
                        for (int q = 0; q < 3; q++) _world.Quad(last + q, last + q + 1, row + q + 1, row + q);
                    last = row;
                }
            }
        }

        static float H(int seed, int k) => Mathf.Repeat(Mathf.Sin(seed * 12.9898f + k * 78.233f) * 43758.5453f, 1f);

        void Draw(in Bit b)
        {
            var L = _world;
            float t = b.Age / b.Life, left = 1f - t;
            switch (b.Shape)
            {
                case Shape.Star:
                {
                    // thin rays round a bright middle: out in a blink, then thinner and gone
                    float r = b.Size * (0.55f + 0.45f * Mathf.Sqrt(t)), wide = 0.16f * left + 0.02f;
                    int n = 9, c = L.Add(b.At, Color.white, 0.95f * left + 0.05f, 0.4f);
                    for (int i = 0; i < n; i++)
                    {
                        float a = (b.Angle + 360f / n * (i + 0.5f * H(b.Seed, i))) * Mathf.Deg2Rad, len = r * (0.55f + 0.65f * H(b.Seed, i + 31));
                        var d = _right * Mathf.Cos(a) + _up * Mathf.Sin(a);
                        var s = (_up * Mathf.Cos(a) - _right * Mathf.Sin(a)) * (r * wide);
                        int p = L.Add(b.At + d * r * 0.16f + s, b.Colour, 0.9f * left, 0.35f), q = L.Add(b.At + d * r * 0.16f - s, b.Colour, 0.9f * left, 0.35f), tip = L.Add(b.At + d * len, b.Colour, 0f, 0.35f);
                        L.Tri(p, tip, q); L.Tri(c, p, q);
                    }
                    break;
                }
                case Shape.Ring:
                {
                    float r = b.Size * (0.25f + 0.75f * (1f - left * left)), w = b.Size * 0.10f * left;
                    Circle(b.At, _right, _up, r, w, b.Colour, 0.85f * left, 0.4f, 26);
                    break;
                }
                case Shape.Streak:
                case Shape.Arc:
                {
                    var d = b.Go.normalized;
                    var side = Vector3.Cross(d, _eye - b.At).normalized * (b.Size * left);
                    float len = Mathf.Min(0.42f, b.Go.magnitude * (b.Shape == Shape.Arc ? 0.055f : 0.060f)) * (0.4f + left);
                    int p = L.Add(b.At + side, b.Colour, left, 0.3f), q = L.Add(b.At - side, b.Colour, left, 0.3f), head = L.Add(b.At + d * b.Size * 1.6f, Color.white, left, 0.3f), tail = L.Add(b.At - d * len, b.Colour, 0f, 0.3f);
                    L.Tri(p, head, q); L.Tri(p, q, tail);
                    break;
                }
                case Shape.Spark:
                    Diamond(b.At, b.Size * Mathf.Sqrt(left), b.Colour, 1f, 0.35f);
                    break;
                case Shape.Drop:
                {
                    var d = b.Go.sqrMagnitude > 0.01f ? b.Go.normalized : Vector3.down;
                    var side = Vector3.Cross(d, _eye - b.At).normalized * b.Size;
                    float a = Mathf.Min(1f, left * 3f);
                    int p = L.Add(b.At + side, b.Colour, a, 0f), q = L.Add(b.At - side, b.Colour, a, 0f), head = L.Add(b.At + d * b.Size * 1.1f, b.Colour, a, 0f), tail = L.Add(b.At - d * b.Size * 2.8f, b.Colour, a, 0f);
                    L.Tri(p, head, q); L.Tri(p, q, tail);
                    break;
                }
                case Shape.Puff:
                {
                    // a soft ball, a little darker underneath
                    float r = b.Size * (0.55f + 0.75f * Mathf.Sqrt(t)), a = 0.9f * Mathf.Min(1f, left * 1.8f);
                    int c = L.Add(b.At + _up * r * 0.2f, Color.white, a, 0f), first = L.At.Count;
                    const int n = 12;
                    for (int i = 0; i < n; i++)
                    {
                        float q = 6.2832f * i / n;
                        var d = (_right * Mathf.Cos(q) + _up * Mathf.Sin(q)) * r;
                        var tone = Color.Lerp(b.Colour, b.Colour * 0.88f, 0.5f - 0.5f * Mathf.Sin(q));
                        L.Add(b.At + d * 0.62f, tone, a * 0.85f, 0f);
                        L.Add(b.At + d, tone, 0f, 0f);
                    }
                    for (int i = 0; i < n; i++)
                    {
                        int p = first + i * 2, q = first + (i + 1) % n * 2;
                        L.Tri(c, p, q);
                        L.Quad(p, p + 1, q + 1, q);
                    }
                    break;
                }
                case Shape.Petal:
                {
                    bool lies = b.At.y <= 0.016f;
                    float spin = b.Angle + (lies ? 0f : b.Age * (150f + 190f * H(b.Seed, 1)));
                    Leaf(b.At, lies ? Quaternion.Euler(90f, b.Angle, 0f) : Quaternion.Euler(spin, spin * 0.6f + b.Angle, spin * 0.35f), b.Size, b.Colour, Mathf.Min(1f, left * 5f));
                    break;
                }
                case Shape.Line:
                {
                    // the cut's own line: long and thin at once, then thinner
                    var d = b.Go;
                    var side = Vector3.Cross(d, _eye - b.At).normalized * (b.Size * left);
                    float half = b.Length * 0.5f * (0.7f + 0.3f * Mathf.Sqrt(t));
                    int p = L.Add(b.At + side, b.Colour, 0.95f * left + 0.05f, 0.3f), q = L.Add(b.At - side, b.Colour, 0.95f * left + 0.05f, 0.3f), h = L.Add(b.At + d * half, b.Colour, 0.4f * left, 0.3f), k = L.Add(b.At - d * half, b.Colour, 0.4f * left, 0.3f);
                    L.Tri(p, h, q); L.Tri(p, q, k);
                    break;
                }
                case Shape.Glint:
                {
                    float r = b.Size * Mathf.Sin(Mathf.Clamp01(t * 1.15f) * Mathf.PI);
                    for (int i = 0; i < 2; i++)
                    {
                        float a = (i * 90f + 14f + t * 40f) * Mathf.Deg2Rad;
                        var d = _right * Mathf.Cos(a) + _up * Mathf.Sin(a);
                        var s = (_up * Mathf.Cos(a) - _right * Mathf.Sin(a)) * (r * 0.09f);
                        int p = L.Add(b.At + s, b.Colour, 1f, 0.5f), q = L.Add(b.At - s, b.Colour, 1f, 0.5f), h = L.Add(b.At + d * r, b.Colour, 0f, 0.5f), k = L.Add(b.At - d * r, b.Colour, 0f, 0.5f);
                        L.Tri(p, h, q); L.Tri(p, q, k);
                    }
                    break;
                }
            }
        }

        /// <summary>A petal on its way down: slow, this way and that, with the wind; then it lies there.</summary>
        static void Fall(ref Bit b, float dt)
        {
            if (b.At.y <= 0.016f && b.Go.y <= 0f) return;
            float w = b.Age * (2.2f + 1.6f * H(b.Seed, 2)) + b.Seed;
            b.Go = Vector3.Lerp(b.Go, BladeStage.Wind * 0.42f + new Vector3(0.45f * Mathf.Sin(w), -0.62f - 0.22f * Mathf.Sin(w * 1.9f), 0.40f * Mathf.Cos(w * 0.8f)), 1f - Mathf.Exp(-dt * 3f));
            b.At += b.Go * dt;
            if (b.At.y < 0.015f) b.At.y = 0.015f;
        }

        /// <summary>The petals that are always there: a few before the eye, wherever it goes; each comes round again and again.</summary>
        void OnTheWind(Camera camera)
        {
            const float wide = 13f, high = 4.2f;
            int n = Mathf.RoundToInt(46 * Windy);
            var c = _eye + camera.transform.forward * 5.5f;
            static float Round(float v, float about, float size) => about + Mathf.Repeat(v - about + size * 0.5f, size) - size * 0.5f;
            for (int i = 0; i < n; i++)
            {
                float h = H(i, 3), w = _clock * (1.3f + 0.8f * h) + i;
                var at = new Vector3(H(i, 1) * wide + _clock * (0.75f + 0.55f * h) + 0.35f * Mathf.Sin(w), -_clock * (0.16f + 0.14f * H(i, 4)) + H(i, 5) * high, H(i, 2) * wide + 0.3f * Mathf.Sin(w * 0.7f) + _clock * 0.08f);
                at = new Vector3(Round(at.x, c.x, wide), Mathf.Repeat(at.y, high) + 0.05f, Round(at.z, c.z, wide));
                // (none pops in or out: they thin away at the edges, near the ground and before the eye)
                float a = Mathf.Clamp01((wide * 0.5f - Mathf.Max(Mathf.Abs(at.x - c.x), Mathf.Abs(at.z - c.z))) * 1.2f) * Mathf.Clamp01((high - at.y) * 2f) * Mathf.Clamp01(at.y * 3f) * Mathf.Clamp01((at - _eye).magnitude - 0.7f);
                if (a <= 0.02f) continue;
                Leaf(at, Quaternion.Euler(w * 95f, w * 60f, w * 41f), 0.028f + 0.018f * H(i, 6), Petals[i % Petals.Length], a);
            }
        }

        /// <summary>One petal: two halves folded a little along its middle.</summary>
        void Leaf(Vector3 at, Quaternion turn, float size, Color colour, float alpha)
        {
            var L = _world;
            Vector3 x = turn * Vector3.right * size, y = turn * Vector3.up * (size * 0.66f), z = turn * Vector3.forward * (size * 0.30f);
            float light = 0.80f + 0.20f * Mathf.Abs((turn * Vector3.forward).y);
            var c = colour * light;
            var dark = c * 0.90f;
            int tip = L.Add(at + x, c, alpha, 0f), foot = L.Add(at - x, dark, alpha, 0f), up = L.Add(at + y + z, c, alpha, 0f), down = L.Add(at - y + z, dark, alpha, 0f);
            L.Tri(foot, up, tip); L.Tri(foot, tip, down);
        }

        void Diamond(Vector3 at, float r, Color c, float a, float glow)
        {
            var L = _world;
            L.Quad(L.Add(at + _right * r, c, a, glow), L.Add(at + _up * r, c, a, glow), L.Add(at - _right * r, c, a, glow), L.Add(at - _up * r, c, a, glow));
        }

        void Circle(Vector3 at, Vector3 x, Vector3 y, float r, float w, Color c, float a, float glow, int n)
        {
            var L = _world;
            int first = L.At.Count;
            for (int i = 0; i < n; i++)
            {
                float q = 6.2832f * i / n;
                var d = x * Mathf.Cos(q) + y * Mathf.Sin(q);
                L.Add(at + d * Mathf.Max(0f, r - w), c, 0f, glow); L.Add(at + d * r, c, a, glow); L.Add(at + d * (r + w * 0.35f), c, 0f, glow);
            }
            for (int i = 0; i < n; i++)
            {
                int p = first + i * 3, q = first + (i + 1) % n * 3;
                L.Quad(p, p + 1, q + 1, q);
                L.Quad(p + 1, p + 2, q + 2, q + 1);
            }
        }
    }
}
