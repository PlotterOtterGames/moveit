using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Runner
{
    /// <summary>
    /// What answers Dino's moves (2026-12-23), each for a reason: a puff where a foot pushes off (one sees the speed), a ring of puffs where he
    /// lands (one sees the jump is over), dust along a slide, a few sparks where an egg was, his eggs flying off when he bumps into
    /// something, stars round his head when he sits, paper for a record; and blossom on the wind, a few petals at a time (they come by faster than the
    /// far valley: one feels how fast one is). Everything is one mesh made anew each frame (Tundu/VrapoBits); the eggs are
    /// real eggs, drawn with the others.
    /// </summary>
    public sealed class RunnerFx : MonoBehaviour
    {
        struct Bit
        {
            public Vector3 At, Speed;
            public float Size, Age, Life, Turn, Spin, Falls;
            public Color32 Colour;
            public byte Shape;          // 0 a puff (shrinks), 1 a star (shrinks), 2 a paper, 3 a petal
            public bool Rides;          // goes with the ground
        }

        struct Loose { public Vector3 At, Speed, Spin; public float Age; }

        [SerializeField] Material material;
        const int Most = 260;
        const float LooseLife = 1.15f;

        readonly List<Bit> _bits = new List<Bit>(Most);
        readonly List<Loose> _loose = new List<Loose>();
        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Color32> _c = new List<Color32>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _t = new List<int>();
        Mesh _mesh;
        Transform _eye;
        Vector3 _dizzyAt;
        bool _dizzy;
        float _slideDue;

        static readonly Color32 Dust = new Color32(250, 226, 178, 255), Gold = new Color32(255, 205, 70, 255), Pale = new Color32(255, 250, 235, 255), Coral = new Color32(255, 107, 87, 255);
        static readonly Color32[] Paper = { new Color32(255, 201, 60, 255), new Color32(255, 90, 78, 255), new Color32(63, 178, 240, 255), new Color32(255, 255, 255, 255) };

        public void Setup(Camera cam)
        {
            _eye = cam != null ? cam.transform : null;
            _mesh = new Mesh { name = "Vrapo bits", bounds = new Bounds(Vector3.zero, Vector3.one * 400f) };
            _mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r = gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void OnDestroy() { if (_mesh != null) Destroy(_mesh); }

        public void Clear() { _bits.Clear(); _loose.Clear(); _dizzy = false; }

        static float R(float a, float b) => Random.Range(a, b);

        const int Petals = 12;
        static readonly Color32[] Petal = { new Color32(255, 150, 190, 255), new Color32(255, 246, 236, 255), new Color32(255, 214, 90, 255), new Color32(190, 230, 110, 255) };

        /// <summary>Petals on the wind; the first time (nothing in the air yet) all along the view, then only from ahead. They stay over the meadows and
        /// drift away from the path: nothing that means nothing flies through the lanes.</summary>
        void Blossom()
        {
            int have = 0;
            foreach (var b in _bits) if (b.Shape == 3) have++;
            for (bool first = have == 0; have < Petals; have++)
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                Add(new Vector3(side * R(3.8f, 9f), R(0.8f, 5f), first ? R(4f, 34f) : R(26f, 40f)), new Vector3(side * R(0.1f, 0.8f), R(-0.35f, -0.1f), 0f), R(0.07f, 0.10f), R(5f, 9f), Petal[Random.Range(0, Petal.Length)], 3, 0f, true, R(-2.5f, 2.5f));
            }
        }

        void Add(Vector3 at, Vector3 speed, float size, float life, Color32 colour, byte shape = 0, float falls = 0f, bool rides = true, float spin = 0f)
        {
            if (_bits.Count >= Most) return;
            _bits.Add(new Bit { At = at, Speed = speed, Size = size, Life = life, Colour = colour, Shape = shape, Falls = falls, Rides = rides, Turn = R(0f, 6.28f), Spin = spin });
        }

        public void TakeOff(Vector3 at)
        {
            for (int i = 0; i < 5; i++) { float a = i * 1.256f + 0.3f; Add(at + new Vector3(Mathf.Cos(a) * 0.3f, 0.1f, Mathf.Sin(a) * 0.2f), new Vector3(Mathf.Cos(a) * 1.7f, 0.5f, Mathf.Sin(a) * 1.2f + 1.5f), 0.11f + 0.05f * (i * 2 % 5) / 2f, 0.30f, Dust); }
        }

        public void Land(Vector3 at)
        {
            for (int i = 0; i < 9; i++) { float a = i * 0.698f; Add(at + new Vector3(Mathf.Cos(a) * 0.35f, 0.1f, Mathf.Sin(a) * 0.25f), new Vector3(Mathf.Cos(a) * 3f, 0.6f, Mathf.Sin(a) * 2f + 1.5f), 0.13f + 0.05f * (i * 4 % 9) / 4f, 0.34f, Dust); }
        }

        public void Aside(Vector3 at, float way)
        {
            for (int i = 0; i < 3; i++) Add(at + new Vector3(-way * 0.2f, 0.1f, R(-0.2f, 0.2f)), new Vector3(-way * R(1.2f, 2.4f), R(0.4f, 0.9f), 2f), R(0.16f, 0.22f), 0.32f, Dust);
        }

        public void Slide(Vector3 at, float dt)
        {
            _slideDue += dt * 26f;
            for (; _slideDue >= 1f; _slideDue -= 1f)
                Add(at + new Vector3(R(-0.35f, 0.35f), 0.08f, R(-0.6f, 0.2f)), new Vector3(R(-1.6f, 1.6f), R(0.5f, 1.3f), 3f), R(0.08f, 0.17f), 0.32f, Dust);
        }

        public void Egg(Vector3 at)
        {
            for (int i = 0; i < 6; i++) { float a = i * 1.047f + R(-0.2f, 0.2f); Add(at, new Vector3(Mathf.Cos(a) * 3.2f, Mathf.Sin(a) * 3.2f + 0.8f, 0f), 0.13f, 0.30f, i % 2 == 0 ? Gold : Pale, 1, 6f, false, 5f); }
        }

        /// <summary>He bumped into something: a flash of stars, and as many eggs as he had (a dozen at most) hop away.</summary>
        public void Bump(Vector3 at, int eggs)
        {
            for (int i = 0; i < 8; i++) { float a = i * 0.785f + 0.2f; Add(at, new Vector3(Mathf.Cos(a) * 5f, Mathf.Sin(a) * 5f, -0.5f), 0.30f, 0.36f, i % 2 == 0 ? Gold : Pale, 1, 0f, false, 6f); }
            int n = Mathf.Min(eggs, 12);
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * (0.08f + 0.84f * (n == 1 ? 0.5f : i / (n - 1f)));
                _loose.Add(new Loose { At = at, Speed = new Vector3(Mathf.Cos(a) * R(2.6f, 4.2f), 3.2f + Mathf.Sin(a) * R(2f, 3.4f), R(1f, 4.5f)), Spin = new Vector3(R(-360f, 360f), 0f, R(-360f, 360f)) });
            }
        }

        /// <summary>A thing is gone: a cloud where it was, as wide as its lane or as the path.</summary>
        public void Poof(Vector3 at, float wide)
        {
            int n = wide > 1f ? 20 : 9;
            for (int i = 0; i < n; i++)
            {
                float a = R(0f, 6.28f);
                Add(at + new Vector3(R(-1.1f, 1.1f) * wide, R(0.2f, 1.3f), R(-0.4f, 0.4f)), new Vector3(Mathf.Cos(a) * 1.8f, R(0.4f, 1.6f), Mathf.Sin(a) * 1.2f + 2f), R(0.14f, 0.30f), R(0.30f, 0.45f), Dust);
            }
        }

        public void Dizzy(bool on, Vector3 head = default) { _dizzy = on; _dizzyAt = head; }

        public void Record(Vector3 at)
        {
            for (int i = 0; i < 90; i++)
                Add(at + new Vector3(R(-0.4f, 0.4f), 0f, R(-0.3f, 0.3f)), new Vector3(R(-3.6f, 3.6f), R(4f, 8.5f), R(-1f, 1f)), R(0.09f, 0.14f), R(1.6f, 2.6f), Paper[i % Paper.Length], 2, 7f, false, R(-9f, 9f));
        }

        /// <summary>speed: the ground's (m/s).</summary>
        public void Tick(float dt, float speed, RunnerWorld world)
        {
            Blossom();
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                b.Age += dt;
                if (b.Age >= b.Life || b.Shape == 3 && b.At.z < 0f) { _bits[i] = _bits[_bits.Count - 1]; _bits.RemoveAt(_bits.Count - 1); continue; }
                b.Speed.y -= b.Falls * dt;
                if (b.Shape == 2) b.Speed *= Mathf.Exp(-1.6f * dt);     // paper sails
                b.At += b.Speed * dt;
                if (b.Shape == 3) b.At.x += Mathf.Sin(b.Age * 2.2f + b.Turn) * 0.5f * dt;
                if (b.Rides) b.At.z -= speed * dt;
                b.Turn += b.Spin * dt;
                _bits[i] = b;
            }
            for (int i = _loose.Count - 1; i >= 0; i--)
            {
                var e = _loose[i];
                e.Age += dt;
                if (e.Age > LooseLife) { _loose.RemoveAt(i); continue; }
                e.Speed.y -= 17f * dt;
                e.At += e.Speed * dt;
                e.At.z -= speed * 0.55f * dt;
                if (e.At.y < 0.28f && e.Speed.y < 0f) { e.At.y = 0.28f; e.Speed.y *= -0.55f; }
                _loose[i] = e;
                float s = Mathf.Clamp01((LooseLife - e.Age) / 0.25f);
                world.Egg(Matrix4x4.TRS(e.At, Quaternion.Euler(e.Spin * e.Age), Vector3.one * s));
            }
            Build();
        }

        void Build()
        {
            if (_mesh == null || _eye == null) return;
            _v.Clear(); _c.Clear(); _uv.Clear(); _t.Clear();
            Vector3 right = _eye.right, up = _eye.up;
            foreach (var b in _bits)
            {
                float k = b.Age / b.Life;
                if (b.Shape == 0) Puff(b.At, right, up, b.Size * (0.55f + 1.3f * k) * Mathf.Sqrt(1f - k * k), b.Colour);
                else if (b.Shape == 1) Star(b.At, right, up, b.Size * (1f - k * k), b.Turn, b.Colour);
                else if (b.Shape == 2) Sheet(b, right, up, k);
                else PetalOf(b, right, up, k);
            }
            if (_dizzy)
                for (int i = 0; i < 3; i++)
                {
                    float a = Time.time * 3.6f + i * 2.0944f;
                    Star(_dizzyAt + new Vector3(Mathf.Cos(a) * 0.62f, 0.05f * Mathf.Sin(a * 2f), Mathf.Sin(a) * 0.42f), right, up, 0.17f, a, Gold);
                }
            _mesh.Clear();
            if (_v.Count == 0) return;
            _mesh.SetVertices(_v);
            _mesh.SetColors(_c);
            _mesh.SetUVs(0, _uv);
            _mesh.SetTriangles(_t, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 400f);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 col, bool round)
        {
            int o = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (int i = 0; i < 4; i++) _c.Add(col);
            float r = round ? 1f : 0f;
            _uv.Add(new Vector2(-r, -r)); _uv.Add(new Vector2(-r, r)); _uv.Add(new Vector2(r, r)); _uv.Add(new Vector2(r, -r));
            _t.Add(o); _t.Add(o + 1); _t.Add(o + 2); _t.Add(o); _t.Add(o + 2); _t.Add(o + 3);
        }

        void Puff(Vector3 at, Vector3 right, Vector3 up, float r, Color32 c) => Quad(at - (right + up) * r, at + (up - right) * r, at + (right + up) * r, at + (right - up) * r, c, true);

        void Star(Vector3 at, Vector3 right, Vector3 up, float r, float turn, Color32 c)
        {
            int o = _v.Count;
            _v.Add(at); _c.Add(c); _uv.Add(Vector2.zero);
            for (int i = 0; i < 10; i++)
            {
                float a = turn + i * 0.62832f, k = i % 2 == 0 ? r : r * 0.5f;
                _v.Add(at + (right * Mathf.Sin(a) + up * Mathf.Cos(a)) * k); _c.Add(c); _uv.Add(Vector2.zero);
                _t.Add(o); _t.Add(o + 1 + i); _t.Add(o + 1 + (i + 1) % 10);
            }
        }

        void Sheet(in Bit b, Vector3 right, Vector3 up, float k)
        {
            // a paper turning over in the air
            float c = Mathf.Cos(b.Turn), s = Mathf.Sin(b.Turn), flip = Mathf.Cos(b.Turn * 2.3f), r = b.Size * Mathf.Clamp01((1f - k) * 5f);
            Vector3 u = (right * c + up * s) * r, w = (up * c - right * s) * (r * 0.7f * flip);
            Quad(b.At - u - w, b.At - u + w, b.At + u + w, b.At + u - w, b.Colour, false);
        }

        static readonly Vector2[] Outline = { new Vector2(-1f, 0f), new Vector2(-0.45f, 0.42f), new Vector2(0.25f, 0.62f), new Vector2(0.82f, 0.40f), new Vector2(1f, 0f), new Vector2(0.82f, -0.40f), new Vector2(0.25f, -0.62f), new Vector2(-0.45f, -0.42f) };

        void PetalOf(in Bit b, Vector3 right, Vector3 up, float k)
        {
            // pointed where it hung, round at its end, turning over; it's gone before it could pass close to the camera
            float c = Mathf.Cos(b.Turn), s = Mathf.Sin(b.Turn), flip = Mathf.Cos(b.Turn * 2.3f), r = b.Size * Mathf.Clamp01((1f - k) * 5f) * Mathf.Clamp01(k * 12f) * Mathf.Clamp01(b.At.z * 0.4f);
            if (r <= 0f) return;
            Vector3 u = (right * c + up * s) * r, w = (up * c - right * s) * (r * flip);
            Color32 root = Color32.Lerp(b.Colour, new Color32(150, 70, 110, 255), 0.35f);
            int o = _v.Count;
            for (int i = 0; i < Outline.Length; i++)
            {
                _v.Add(b.At + u * Outline[i].x + w * Outline[i].y);
                _c.Add(i == 0 ? root : b.Colour);
                _uv.Add(Vector2.zero);
                if (i > 1) { _t.Add(o); _t.Add(o + i - 1); _t.Add(o + i); }
            }
        }
    }
}
