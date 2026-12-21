using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// Boks!'s effects, after Wii Sports Boxing's (<see cref="RingFeel"/>): the burst a hit makes with its streaks, sparks and
    /// sweat, the ring of a big one, a block's green pop, the wisps behind the gloves, the ghosts a dodge leaves, the dust of a
    /// fall, the stars round a rocked head, soft shadows, and the lines in from the screen's edges when the person is hit. All
    /// of it coloured triangles in two meshes made anew every frame (one in the world, one over everything): two draw calls.
    /// Ages run in the bout's time, so a slow moment holds them in the air.
    /// </summary>
    public sealed class RingFx
    {
        enum Shape { Star, Streak, Spark, Drop, Ring, Dash, Puff, Ghost, Paper }

        /// <summary>The boxers are drawn bigger than the rules have them (<see cref="RingStage"/>): so is what flies off them.</summary>
        const float Big = 1.5f;

        struct Bit
        {
            public Shape Shape;
            public Vector3 At, Go;
            public float Age, Life, Size, Angle, Length;
            public Color Colour;
            public int Seed;
        }

        struct Wisp
        {
            public Vector3 At;
            public float Age, Strength;
            /// <summary>How much of a swing or an uppercut it was (0..1).</summary>
            public float Round;
        }

        sealed class Trail
        {
            public readonly List<Wisp> Wisps = new List<Wisp>();
            public Vector3 Last;
            public bool Has;
            public Color Colour;
        }

        sealed class Layer
        {
            public readonly Mesh Mesh = new Mesh { indexFormat = IndexFormat.UInt16 };
            public readonly List<Vector3> At = new List<Vector3>(2048);
            public readonly List<Color32> Colours = new List<Color32>(2048);
            public readonly List<Vector2> Glow = new List<Vector2>(2048);
            public readonly List<ushort> Corners = new List<ushort>(4096);
            public Renderer Renderer;

            public void Clear() { At.Clear(); Colours.Clear(); Glow.Clear(); Corners.Clear(); }

            public ushort Add(Vector3 at, Color c, float alpha, float glow)
            {
                c.a = Mathf.Clamp01(alpha);
                At.Add(at); Colours.Add(c); Glow.Add(new Vector2(glow, 0f));
                return (ushort)(At.Count - 1);
            }

            public void Tri(int a, int b, int c) { Corners.Add((ushort)a); Corners.Add((ushort)b); Corners.Add((ushort)c); }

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
                Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100f);
            }
        }

        readonly List<Bit> _bits = new List<Bit>(256);
        readonly Trail[] _trails = { new Trail(), new Trail(), new Trail(), new Trail() };
        readonly Layer _world, _screen;
        readonly float[] _lineAt = new float[RingFeel.Lines], _lineLong = new float[RingFeel.Lines], _lineWide = new float[RingFeel.Lines];
        float _linesAge = 99f, _linesReach;
        int _seed;
        Vector3 _right, _up, _eye;

        /// <summary>The bits flying now (tests).</summary>
        public int Flying => _bits.Count;
        /// <summary>The lines over the screen are showing (tests).</summary>
        public bool LinesShow => _linesAge < RingFeel.LinesLife;

        public RingFx(Transform parent, Material world, Material screen)
        {
            _world = NewLayer("Effects", parent, world);
            _screen = NewLayer("Lines", parent, screen);
        }

        static Layer NewLayer(string name, Transform parent, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var layer = new Layer();
            layer.Mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = layer.Mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            layer.Renderer = r;
            return layer;
        }

        public void Destroy()
        {
            Object.Destroy(_world.Mesh);
            Object.Destroy(_screen.Mesh);
        }

        public void Clear()
        {
            _bits.Clear();
            foreach (var t in _trails) { t.Wisps.Clear(); t.Has = false; }
            _linesAge = 99f;
        }

        static float R(float a, float b) => Random.Range(a, b);

        void Add(Shape shape, Vector3 at, Vector3 go, float life, float size, Color colour, float angle = 0f, float length = 0f) =>
            _bits.Add(new Bit { Shape = shape, At = at, Go = go, Life = life, Size = size, Colour = colour, Angle = angle, Length = length, Seed = ++_seed });

        /// <summary>A direction across the screen.</summary>
        Vector3 Across(float angle) => _right * Mathf.Cos(angle) + _up * Mathf.Sin(angle);

        // ---- what happens

        /// <summary>A punch lands: at <paramref name="at"/>, pushing along <paramref name="push"/> (world); the sweat flies off
        /// the head at <paramref name="head"/>.</summary>
        public void Hit(Vector3 at, Vector3 push, Vector3 head, in HitLook look, Color colour)
        {
            at = Vector3.MoveTowards(at, _eye, 0.24f);  // before the head it lands on
            // (one on your own head is close to the camera: no bigger in the picture than one on theirs)
            float near = Mathf.Clamp((at - _eye).magnitude / 4.2f, 0.45f, 1f), burst = look.Burst * Big * near;
            Add(Shape.Star, at, Vector3.zero, RingFeel.BurstLife, burst, colour, R(0f, 6.28f), look.Spikes);
            float turn = R(0f, 6.28f);
            for (int i = 0; i < look.Streaks; i++)
                Add(Shape.Streak, at, Across(turn + (i + R(-0.3f, 0.3f)) * 6.2832f / look.Streaks), RingFeel.StreakLife * R(0.8f, 1.2f), burst, colour);
            for (int i = 0; i < look.Sparks; i++)
            {
                var go = (Across(R(0f, 6.28f)) + (_eye - at).normalized * R(-0.2f, 0.4f)) * (burst * R(5f, 11f));
                Add(Shape.Spark, at, go, RingFeel.SparkLife * R(0.75f, 1.25f), R(0.022f, 0.038f) * Big * near, colour);
            }
            if (look.Ring > 0f) Add(Shape.Ring, at, Vector3.zero, RingFeel.RingLife, look.Ring * Big * near, Color.Lerp(colour, Color.white, 0.6f));
            for (int i = 0; i < look.Drops; i++)
            {
                var off = Across(R(0f, 6.28f));
                var go = push * R(0.5f, 2.1f) + Vector3.up * R(0.4f, 2f) + off * R(0.5f, 1.4f);
                Add(Shape.Drop, head + off * R(0.20f, 0.27f), go * 1.25f, RingFeel.DropLife * R(1f - RingFeel.DropVaries, 1f + RingFeel.DropVaries),
                    R(0.009f, 0.017f) * near, RingFeel.Sweat);
            }
        }

        /// <summary>A glove stops a punch.</summary>
        public void Block(Vector3 at, float strength)
        {
            at = Vector3.MoveTowards(at, _eye, 0.2f);
            float size = RingFeel.BlockRing * Big * Mathf.Lerp(0.75f, 1.15f, strength);
            Add(Shape.Ring, at, Vector3.zero, RingFeel.BlockLife, size, RingFeel.OnBlock);
            for (int i = 0; i < RingFeel.BlockDashes; i++)
                Add(Shape.Dash, at, Across((i + R(-0.25f, 0.25f)) * 6.2832f / RingFeel.BlockDashes), RingFeel.BlockLife * R(0.8f, 1.15f), size, RingFeel.OnBlock);
        }

        /// <summary>The person is hit: lines in from the screen's edges.</summary>
        public void Lines(float reach)
        {
            _linesAge = 0f;
            _linesReach = reach;
            for (int i = 0; i < RingFeel.Lines; i++)
            {
                _lineAt[i] = (i + R(0.1f, 0.9f)) * 6.2832f / RingFeel.Lines;
                _lineLong[i] = R(0.4f, 1f);
                _lineWide[i] = R(0.02f, 0.075f);
            }
        }

        /// <summary>Where the dodging head just was.</summary>
        public void Ghost(Vector3 head, float radius, Color colour) => Add(Shape.Ghost, head, Vector3.zero, 12 * RingRules.Frame, radius, colour);

        static readonly Color Shade = new Color(0.10f, 0.22f, 0.28f);
        static readonly Color[] Papers = { new Color(0f, 0.55f, 1f), new Color(0.75f, 0.86f, 1f), Color.white, new Color(0.45f, 0.5f, 0.58f), new Color(0.1f, 0.72f, 0.95f) };

        /// <summary>Paper from the roof for the one who won (Wii's blue and silver).</summary>
        public void Confetti(Vector3 over, int count)
        {
            for (int i = 0; i < count; i++)
                Add(Shape.Paper, over + new Vector3(R(-2.4f, 2.4f), R(1.1f, 4.2f), R(-1.1f, 1.6f)), new Vector3(R(-0.6f, 0.6f), R(-1.4f, -0.4f), 0f), R(5f, 8f), R(0.026f, 0.044f),
                    Papers[i % Papers.Length], R(0f, 6.28f));
        }

        /// <summary>Someone lands on the mat.</summary>
        public void Dust(Vector3 at)
        {
            for (int i = 0; i < 16; i++)
            {
                float a = (i + R(-0.3f, 0.3f)) * 6.2832f / 16f;
                Add(Shape.Puff, at + new Vector3(Mathf.Cos(a) * 0.2f, R(0.02f, 0.08f), Mathf.Sin(a) * 0.15f),
                    new Vector3(Mathf.Cos(a) * R(1f, 2f), R(0.1f, 0.5f), Mathf.Sin(a) * R(0.6f, 1.4f)), R(0.35f, 0.6f), R(0.08f, 0.15f), new Color(0.93f, 0.97f, 1f));
            }
        }

        // ---- every frame

        /// <summary>Everything older by <paramref name="bout"/> bout seconds (slowed with it) and <paramref name="real"/> real
        /// ones (the lines over the person's own screen).</summary>
        public void Step(float bout, float real)
        {
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                // a frozen moment keeps the streaks, sparks and sweat in the air, but not the flash before the face
                float dt = b.Shape == Shape.Star || b.Shape == Shape.Ring ? Mathf.Max(bout, real * 0.4f) : bout;
                b.Age += dt;
                if (b.Age >= b.Life) { _bits.RemoveAt(i); continue; }
                switch (b.Shape)
                {
                    case Shape.Drop:
                        b.Go += Vector3.down * (7f * dt);
                        b.At += b.Go * dt;
                        if (b.At.y < 0.01f) { _bits.RemoveAt(i); continue; }
                        break;
                    case Shape.Spark:
                        b.Go *= Mathf.Exp(-7f * dt);
                        b.At += b.Go * dt;
                        break;
                    case Shape.Paper:
                        b.Go = Vector3.Lerp(b.Go, new Vector3(0.35f * Mathf.Sin(b.Age * 2.2f + b.Seed), -0.75f, 0f), 1f - Mathf.Exp(-2.4f * dt));
                        b.At += b.Go * dt;
                        if (b.At.y < 0.01f) { b.At.y = 0.01f; b.Go = Vector3.zero; }
                        break;
                    case Shape.Puff:
                        b.Go *= Mathf.Exp(-4f * dt);
                        b.At += b.Go * dt;
                        break;
                }
                _bits[i] = b;
            }
            _linesAge += Mathf.Max(bout, real * 0.5f);
        }

        /// <summary>A glove this frame: leaves a wisp where it passed if it's fast. <paramref name="own"/>: its owner's time (a
        /// person's hands never slow down).</summary>
        public void Glove(int index, Vector3 at, Color colour, bool flying, float own, float round = 0f)
        {
            var t = _trails[index];
            t.Colour = colour;
            for (int i = t.Wisps.Count - 1; i >= 0; i--)
            {
                var w = t.Wisps[i];
                w.Age += own / (1f + RingFeel.TrailLonger * w.Round);
                if (w.Age >= RingFeel.TrailLife) t.Wisps.RemoveAt(i);
                else t.Wisps[i] = w;
            }
            float speed = t.Has && own > 1e-5f ? (at - t.Last).magnitude / own / Big : 0f;
            if (speed > 30f) { t.Wisps.Clear(); speed = 0f; }  // put somewhere else
            float s = Mathf.InverseLerp(RingFeel.TrailFrom, RingFeel.TrailFull, speed) * (flying ? 1f : 0.55f);
            if (t.Has && own > 1e-5f && (s > 0f || t.Wisps.Count > 0)) t.Wisps.Add(new Wisp { At = at, Strength = s, Round = round });
            t.Last = at;
            t.Has = true;
        }

        /// <summary>The frame's meshes. <paramref name="shadows"/>: where each boxer's body is over the floor (y = how big);
        /// <paramref name="dizzy"/>: the heads with stars round them (w = how much).</summary>
        public void Draw(Camera camera, Vector3[] shadows, Vector4[] dizzy)
        {
            var view = camera.transform;
            _right = view.right; _up = view.up; _eye = view.position;
            _world.Clear();
            foreach (var s in shadows) if (s.y > 0f) Blot(new Vector3(s.x, 0.010f, s.z), s.y);
            foreach (var t in _trails) Ribbon(t);
            foreach (var b in _bits) Shown(b);
            foreach (var d in dizzy) if (d.w > 0f) Stars(d, d.w);
            _world.Upload();
            _screen.Clear();
            if (_linesAge < RingFeel.LinesLife) ScreenLines(camera);
            _screen.Upload();
        }

        void Shown(in Bit b)
        {
            float t = b.Age / b.Life;
            switch (b.Shape)
            {
                case Shape.Star: Star(b, t); break;
                case Shape.Streak:
                {
                    // a needle flying out of the burst, shorter as it goes
                    float from = b.Size * (0.35f + 1.05f * Out(t)), len = b.Size * 0.75f * (1f - t);
                    Needle(b.At + b.Go * from, b.At + b.Go * (from + len), 0.034f * (1f - 0.5f * t), b.Colour, 1f - t * t, 0.5f);
                    break;
                }
                case Shape.Dash:
                {
                    float from = b.Size * (0.85f + 0.75f * Out(t));
                    Needle(b.At + b.Go * from, b.At + b.Go * (from + b.Size * 0.22f), 0.022f, Color.Lerp(Color.white, b.Colour, 0.4f), 1f - t * t, 0.3f);
                    break;
                }
                case Shape.Spark:
                {
                    float size = b.Size * Near(b.At);
                    Disc(_world, b.At, _right, _up, size * 2.1f, b.Colour, 0.75f * (1f - t), 0f, 0.8f, 8);
                    Disc(_world, b.At, _right, _up, size * (1f - 0.5f * t), Color.Lerp(b.Colour, Color.white, 0.75f), 1f - t * t, 0.6f, 0.4f, 8);
                    break;
                }
                case Shape.Drop:
                {
                    var go = b.Go.sqrMagnitude > 1e-4f ? b.Go.normalized : Vector3.down;
                    float a = Mathf.Clamp01((1f - t) * 3f);
                    float size = b.Size * Near(b.At);
                    Needle(b.At, b.At - go * (size * 3f), size * 1.6f, b.Colour, a * 0.8f, 0.2f);
                    Disc(_world, b.At, _right, _up, size, b.Colour, a, a, 0.2f, 6);
                    break;
                }
                case Shape.Ring:
                {
                    bool block = b.Colour == RingFeel.OnBlock;  // (a block's pops thick and solid, a big hit's runs out thin)
                    float r = b.Size * (0.3f + 0.7f * Out(t)), thick = b.Size * (block ? 0.22f : 0.09f) * (1f - 0.6f * t);
                    Hoop(b.At, r, thick, b.Colour, block ? 0.95f * (1f - t * t) : 0.42f * (1f - t) * (1f - t), block ? 0.35f : 0.8f);
                    break;
                }
                case Shape.Paper:
                {
                    // a scrap of paper, turning over as it falls
                    float spin = b.Angle + b.Age * (3f + 4f * Fixed(b.Seed, 1)), roll = b.Age * (5f + 5f * Fixed(b.Seed, 2));
                    var x = Across(spin) * b.Size;
                    var y = (Across(spin + 1.5708f) * Mathf.Cos(roll)) * (b.Size * 0.8f);
                    float a = Mathf.Clamp01((1f - t) * 5f), lit = 0.65f + 0.35f * Mathf.Abs(Mathf.Cos(roll));
                    var c = new Color(b.Colour.r * lit, b.Colour.g * lit, b.Colour.b * lit);
                    ushort p0 = _world.Add(b.At - x - y, c, a, 0f), p1 = _world.Add(b.At + x - y, c, a, 0f), p2 = _world.Add(b.At + x + y, c, a, 0f), p3 = _world.Add(b.At - x + y, c, a, 0f);
                    _world.Tri(p0, p1, p2);
                    _world.Tri(p0, p2, p3);
                    break;
                }
                case Shape.Puff:
                    Disc(_world, b.At, _right, _up, b.Size * (1f + 1.6f * Out(t)), b.Colour, 0.4f * (1f - t), 0f, 0f, 10);
                    break;
                case Shape.Ghost:
                    Disc(_world, b.At, _right, _up, b.Size, Color.Lerp(b.Colour, Color.white, 0.35f), 0.2f * (1f - t), 0.5f * (1f - t), 0.45f, 16);
                    break;
            }
        }

        static float Out(float t) => 1f - (1f - t) * (1f - t);

        /// <summary>Little things close to the camera are drawn smaller, or a drop off your own head fills the view.</summary>
        float Near(Vector3 at) => Mathf.Min(1f, (at - _eye).magnitude / 2.6f);

        /// <summary>The same number for the same bit every frame.</summary>
        static float Fixed(int seed, int k)
        {
            float v = Mathf.Sin(seed * 12.9898f + k * 78.233f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        /// <summary>The flash where a punch lands, as Wii's: a crown of many thin rays, long and short by turns, white where they
        /// start and in the hit boxer's colour at their ends; its middle is nearly clear, so the face it hit shows.</summary>
        void Star(in Bit b, float t)
        {
            int n = (int)b.Length * 2;
            float size = b.Size * (0.6f + 0.4f * Out(Mathf.Min(1f, t * 2.4f)));
            float a = t < 0.3f ? 1f : 1f - (t - 0.3f) / 0.7f;
            float hole = Mathf.Lerp(0.10f, 0.50f, t), foot = Mathf.Lerp(0.42f, 0.62f, t);  // (it opens from its middle as it goes)
            var hot = Color.Lerp(b.Colour, Color.white, 0.7f);
            var warm = Color.Lerp(b.Colour, Color.white, 0.35f);
            int first = _world.At.Count;
            for (int k = 0; k < n; k++)
            {
                float angle = b.Angle + (k + 0.4f * (Fixed(b.Seed, k) - 0.5f)) * 6.2832f / n;
                _world.Add(b.At + Across(angle) * (size * hole), hot, a * 0.10f, 0.4f);
                _world.Add(b.At + Across(angle) * (size * foot), hot, a * 0.85f, 0.4f);
                // the ray between this foot and the next
                bool big = k % 2 == 0;
                float mid = b.Angle + (k + 0.5f + 0.5f * (Fixed(b.Seed, k + 90) - 0.5f)) * 6.2832f / n;
                _world.Add(b.At + Across(mid) * (size * (big ? Mathf.Lerp(0.92f, 1.25f, Fixed(b.Seed, k + 40)) : Mathf.Lerp(0.60f, 0.84f, Fixed(b.Seed, k + 40)))), big ? b.Colour : warm, a * 0.62f, 0.4f);
            }
            for (int k = 0; k < n; k++)
            {
                int i = first + k * 3, j = first + (k + 1) % n * 3;
                _world.Tri(i, i + 1, j);
                _world.Tri(j, i + 1, j + 1);
                _world.Tri(i + 1, i + 2, j + 1);
            }
        }

        /// <summary>A needle from <paramref name="a"/> (wide) to <paramref name="b"/> (a point), turned to the camera.</summary>
        void Needle(Vector3 a, Vector3 b, float width, Color c, float alpha, float glow)
        {
            var side = Vector3.Cross(b - a, _eye - a).normalized * (width * 0.5f);
            var back = a - (b - a) * 0.35f;
            ushort i0 = _world.Add(back, c, alpha * 0.4f, glow), i1 = _world.Add(a + side, c, alpha, glow),
                i2 = _world.Add(a - side, c, alpha, glow), i3 = _world.Add(b, Color.Lerp(c, Color.white, 0.3f), alpha, glow);
            _world.Tri(i0, i1, i2);
            _world.Tri(i1, i3, i2);
        }

        /// <summary>Once round, lying on the canvas, as flat as the lamps make a shadow.</summary>
        static readonly Vector3[] Round = MakeRound(16);

        static Vector3[] MakeRound(int n)
        {
            var r = new Vector3[n];
            for (int k = 0; k < n; k++) r[k] = new Vector3(Mathf.Cos(k * 6.2832f / n), 0f, Mathf.Sin(k * 6.2832f / n) * 0.62f);
            return r;
        }

        /// <summary>A soft shadow on the canvas: dark in its middle, nothing at its edge.</summary>
        void Blot(Vector3 at, float r)
        {
            int n = Round.Length;
            ushort centre = _world.Add(at, Shade, 0.50f, 0f);
            for (int k = 0; k < n; k++)
            {
                var d = Round[k] * r;
                _world.Add(at + d * 0.42f, Shade, 0.42f, 0f);
                _world.Add(at + d * 0.72f, Shade, 0.15f, 0f);
                _world.Add(at + d, Shade, 0f, 0f);
            }
            for (int k = 0; k < n; k++)
            {
                int i = centre + 1 + k * 3, j = centre + 1 + (k + 1) % n * 3;
                _world.Tri(centre, i, j);
                for (int m = 0; m < 2; m++) { _world.Tri(i + m, i + m + 1, j + m); _world.Tri(j + m, i + m + 1, j + m + 1); }
            }
        }

        static void Disc(Layer l, Vector3 at, Vector3 x, Vector3 y, float r, Color c, float middle, float edge, float glow, int n)
        {
            ushort centre = l.Add(at, c, middle, glow);
            for (int k = 0; k < n; k++)
            {
                float a = k * 6.2832f / n;
                ushort i = l.Add(at + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * r, c, edge, glow);
                l.Tri(centre, i, k == n - 1 ? centre + 1 : i + 1);
            }
        }

        void Hoop(Vector3 at, float r, float thick, Color c, float alpha, float glow)
        {
            const int n = 28;
            int start = _world.At.Count;
            for (int k = 0; k < n; k++)
            {
                var d = Across(k * 6.2832f / n);
                _world.Add(at + d * (r - thick), c, 0f, glow);
                _world.Add(at + d * (r - thick * 0.15f), Color.Lerp(c, Color.white, 0.35f), alpha, glow);
                _world.Add(at + d * r, c, alpha * 0.5f, glow);
            }
            for (int k = 0; k < n; k++)
            {
                int a = start + k * 3, b = start + (k + 1) % n * 3;
                for (int j = 0; j < 2; j++) { _world.Tri(a + j, a + j + 1, b + j); _world.Tri(b + j, a + j + 1, b + j + 1); }
            }
        }

        /// <summary>The wisp behind a glove: a ribbon through where it's just been, turned to the camera, thinner and fainter with
        /// age.</summary>
        void Ribbon(Trail t)
        {
            int n = t.Wisps.Count;
            if (n < 2) return;
            int start = _world.At.Count, made = 0, of = Streaks.Length;
            for (int i = 0; i < n; i++)
            {
                var w = t.Wisps[i];
                var along = t.Wisps[Mathf.Min(i + 1, n - 1)].At - t.Wisps[Mathf.Max(i - 1, 0)].At;
                var side = Vector3.Cross(along, _eye - w.At);
                if (side.sqrMagnitude < 1e-10f) side = _right;
                float young = 1f - w.Age / RingFeel.TrailLife;
                side = side.normalized * (RingFeel.TrailWidth * Big * 0.5f * (1f + RingFeel.TrailWider * w.Round) * Mathf.Lerp(0.5f, 1f, young));
                // streaks along it, each gone in its own time: it frays at its end
                for (int k = 0; k < of; k++)
                {
                    var (across, much, light, lasts) = Streaks[k];
                    float a = much * Mathf.Clamp01((young - 1f + lasts) / lasts) * w.Strength;
                    _world.Add(w.At + side * across, Color.Lerp(t.Colour, Color.white, light), a, 0.45f);
                }
                if (++made < 2) continue;
                int b = start + (made - 1) * of, p = b - of;
                for (int j = 0; j < of - 1; j++) { _world.Tri(p + j, p + j + 1, b + j); _world.Tri(b + j, p + j + 1, b + j + 1); }
            }
        }

        /// <summary>Across a trail: where, how solid, how light, how much of its life it lasts.</summary>
        static readonly (float, float, float, float)[] Streaks =
        {
            (-1f, 0f, 0f, 0.5f), (-0.72f, 0.75f, 0.25f, 0.55f), (-0.45f, 0.30f, 0f, 0.8f), (-0.10f, 0.95f, 0.55f, 1f), (0.22f, 0.35f, 0.05f, 0.7f), (0.58f, 0.85f, 0.35f, 0.8f), (1f, 0f, 0f, 0.45f),
        };

        /// <summary>Three little stars circling a rocked head.</summary>
        void Stars(Vector3 head, float much)
        {
            for (int s = 0; s < 3; s++)
            {
                float a = Time.unscaledTime * 4.2f + s * 2.0944f;
                var at = head + new Vector3(Mathf.Cos(a) * 0.33f, 0.27f + 0.03f * Mathf.Sin(a * 2f), Mathf.Sin(a) * 0.33f);
                ushort c = _world.Add(at, Color.white, much, 0.2f);
                for (int k = 0; k < 10; k++)
                {
                    float b = k * 0.62832f + 1.5708f + a;
                    ushort i = _world.Add(at + Across(b) * (k % 2 == 0 ? 0.065f : 0.028f), RingFeel.OnCounter, much, 0.1f);
                    _world.Tri(c, i, k == 9 ? c + 1 : i + 1);
                }
            }
        }

        /// <summary>The lines in from the screen's edges, pointing at its middle, drawing back as they go.</summary>
        void ScreenLines(Camera camera)
        {
            const float depth = 0.2f;
            float h = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * depth, w = h * camera.aspect;
            var middle = _eye + camera.transform.forward * depth;
            float t = _linesAge / RingFeel.LinesLife;
            var c = Color.Lerp(new Color(1f, 0.62f, 0.08f), new Color(0.95f, 0.15f, 0.1f), t);
            float a = 0.95f * (1f - t * t);
            Vector3 At(float angle, float r) => middle + _right * (Mathf.Cos(angle) * w * r) + _up * (Mathf.Sin(angle) * h * r);
            for (int i = 0; i < RingFeel.Lines; i++)
            {
                float reach = _linesReach * _lineLong[i] * (1f - 0.8f * Out(t));
                float angle = _lineAt[i], wide = _lineWide[i] * (1f - 0.6f * t);
                // the screen's edge that way (1 = its middle top or side, 1.41 its corner)
                float edge = 1f / Mathf.Max(Mathf.Abs(Mathf.Cos(angle)), Mathf.Abs(Mathf.Sin(angle)));
                ushort i0 = _screen.Add(At(angle - wide, 1.6f), c, a, 0.1f), i1 = _screen.Add(At(angle + wide, 1.6f), c, a, 0.1f),
                    i2 = _screen.Add(At(angle, edge * (1f - reach)), Color.Lerp(c, Color.white, 0.3f), a * 0.85f, 0.1f);
                _screen.Tri(i0, i1, i2);
            }
        }
    }
}
