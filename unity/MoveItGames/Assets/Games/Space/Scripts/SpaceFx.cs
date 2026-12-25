using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Space
{
    /// <summary>
    /// Light and vapour: motes of star dust, puffs, rings, streaks. One mesh a camera, made anew each frame (the quads face
    /// it), one draw call. Shapes: tools/space/hud.py's yjet_fx.png.
    /// </summary>
    public sealed class SpaceFx
    {
        public enum Shape { Soft, Empty, Puff, Ring, EmptyToo, Streak, Star, Full }

        struct Bit
        {
            public Vector3 At, Way, Fall;
            public Color32 Colour;
            public float Age, Life, From, To, Turn, Spin, Drag;
            public Shape Shape;
            public byte Add;
        }

        struct Corner { public Vector3 At; public Color32 Colour; public Vector3 Uv; }
        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 3),
        };

        const int Most = 1500;
        readonly Mesh[] _mesh = new Mesh[2];
        readonly Corner[] _v = new Corner[Most * 4];
        readonly Material _material;
        readonly List<Bit> _bits = new List<Bit>(256);
        readonly System.Random _rng = new System.Random(7);
        int _n;
        Vector3 _eye, _right, _up, _ahead;

        public SpaceFx(Material material)
        {
            _material = material;
            var t = new ushort[Most * 6];
            for (int i = 0; i < Most; i++) { int q = i * 6, p = i * 4; t[q] = (ushort)p; t[q + 1] = (ushort)(p + 2); t[q + 2] = (ushort)(p + 1); t[q + 3] = (ushort)(p + 1); t[q + 4] = (ushort)(p + 2); t[q + 5] = (ushort)(p + 3); }
            for (int i = 0; i < 2; i++)
            {
                var m = _mesh[i] = new Mesh { name = "Fx" };
                m.MarkDynamic();
                m.SetVertexBufferParams(_v.Length, Layout);
                m.SetIndexBufferParams(t.Length, IndexFormat.UInt16);
                m.SetIndexBufferData(t, 0, 0, t.Length);
                m.subMeshCount = 1;
            }
        }

        public void Dispose() { foreach (var m in _mesh) UnityEngine.Object.Destroy(m); }
        public void Clear() => _bits.Clear();
        public void Shift(Vector3 by) { for (int i = 0; i < _bits.Count; i++) { var b = _bits[i]; b.At += by; _bits[i] = b; } }
        public float R() => (float)_rng.NextDouble();
        public Vector3 Ball() { Vector3 v; do v = new Vector3(R() * 2f - 1f, R() * 2f - 1f, R() * 2f - 1f); while (v.sqrMagnitude > 1f); return v; }

        // ---- what flies about

        public void Throw(Shape shape, Vector3 at, Vector3 way, Color colour, float life, float from, float to, bool light, float drag = 1.5f, Vector3 fall = default, float spin = 0f)
        {
            if (_bits.Count > 600) return;
            _bits.Add(new Bit { Shape = shape, At = at, Way = way, Colour = colour, Life = life, From = from, To = to, Add = (byte)(light ? 1 : 0), Drag = drag, Fall = fall, Turn = shape is Shape.Puff or Shape.Star ? R() * 6.28f : 0f, Spin = spin });
        }

        /// <summary>A handful of small stars, all round: solid ones, that show on snow as well as in the night.</summary>
        public void Burst(Vector3 at, Vector3 with, Color colour, int count, float speed, float size)
        {
            for (int i = 0; i < count; i++)
            {
                var d = Ball().normalized * (0.6f + 0.4f * R());
                Throw(Shape.Star, at + d * 0.4f, with + d * speed, Color.Lerp(colour, Color.white, R() * 0.35f), 0.40f + 0.35f * R(), size * (0.6f + 0.6f * R()), 0f, false, 0.7f, default, (R() - 0.5f) * 9f);
            }
        }

        public void Puffs(Vector3 at, Vector3 with, Color colour, int count, float speed, float size)
        {
            for (int i = 0; i < count; i++)
            {
                var d = Ball();
                Throw(Shape.Puff, at + d * size * 0.7f, with + d * speed, Color.Lerp(colour, Color.white, R() * 0.35f), 0.5f + 0.5f * R(), size * (0.6f + 0.5f * R()), size * (1.3f + 0.8f * R()), false, 2.6f, default, (R() - 0.5f) * 2f);
            }
        }

        public void Step(float dt)
        {
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                b.Age += dt;
                if (b.Age >= b.Life) { _bits[i] = _bits[_bits.Count - 1]; _bits.RemoveAt(_bits.Count - 1); continue; }
                b.Way = b.Way * Mathf.Exp(-b.Drag * dt) + b.Fall * dt;
                b.At += b.Way * dt;
                b.Turn += b.Spin * dt;
                _bits[i] = b;
            }
        }

        // ---- a camera's picture

        public void Begin(Camera cam)
        {
            _n = 0;
            var t = cam.transform;
            _eye = t.position;
            _right = t.right;
            _up = t.up;
            _ahead = t.forward;
        }

        static Vector2 Cell(Shape s) => new Vector2((int)s % 4 * 0.25f, (int)s < 4 ? 0.5f : 0f);
        const float Inset = 0.004f;

        void Four(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Shape s, Color32 low, Color32 high, bool light)
        {
            if (_n >= Most) return;
            var u = Cell(s);
            float z = light ? 1f : 0f, x0 = u.x + Inset, x1 = u.x + 0.25f - Inset, y0 = u.y + Inset * 2f, y1 = u.y + 0.5f - Inset * 2f;
            int i = _n++ * 4;
            _v[i] = new Corner { At = a, Colour = low, Uv = new Vector3(x0, y0, z) };
            _v[i + 1] = new Corner { At = b, Colour = low, Uv = new Vector3(x1, y0, z) };
            _v[i + 2] = new Corner { At = c, Colour = high, Uv = new Vector3(x0, y1, z) };
            _v[i + 3] = new Corner { At = d, Colour = high, Uv = new Vector3(x1, y1, z) };
        }

        /// <summary>A picture facing the camera.</summary>
        public void Face(Shape s, Vector3 at, float size, Color colour, bool light, float turn = 0f)
        {
            float near = Vector3.Dot(at - _eye, _ahead);
            if (colour.a <= 0.004f || near < 1.2f) return;
            size *= Mathf.Clamp01((near - 1.2f) / 4f);      // (nothing fills the picture as it flies past the eye)
            Vector3 r = _right, u = _up;
            if (turn != 0f) { float c = Mathf.Cos(turn), q = Mathf.Sin(turn); r = _right * c + _up * q; u = _up * c - _right * q; }
            r *= size * 0.5f; u *= size * 0.5f;
            Color32 k = colour.linear;     // (the screen is linear; corners are taken as they are)
            Four(at - r - u, at + r - u, at - r + u, at + r + u, s, k, k, light);
        }

        /// <summary>A picture lying in a plane of its own.</summary>
        public void Flat(Shape s, Vector3 at, Vector3 right, Vector3 up, Color colour, bool light)
        {
            Color32 k = colour.linear;
            Four(at - right - up, at + right - up, at - right + up, at + right + up, s, k, k, light);
        }

        /// <summary>A soft beam from one place to another, turned to the camera.</summary>
        public void Beam(Vector3 from, Vector3 to, float wide, Color low, Color high, bool light)
        {
            var side = Vector3.Cross(to - from, (from + to) * 0.5f - _eye).normalized * wide * 0.5f;
            // (the streak's shape is soft across: its picture lies on its side)
            if (_n >= Most) return;
            var u = Cell(Shape.Streak);
            float z = light ? 1f : 0f, x = u.x + 0.125f, y0 = u.y + Inset * 2f, y1 = u.y + 0.5f - Inset * 2f;
            int i = _n++ * 4;
            Color32 a = low.linear, b = high.linear;
            _v[i] = new Corner { At = from - side, Colour = a, Uv = new Vector3(x, y0, z) };
            _v[i + 1] = new Corner { At = from + side, Colour = a, Uv = new Vector3(x, y1, z) };
            _v[i + 2] = new Corner { At = to - side, Colour = b, Uv = new Vector3(x, y0, z) };
            _v[i + 3] = new Corner { At = to + side, Colour = b, Uv = new Vector3(x, y1, z) };
        }

        /// <summary>A shadow, laid on the ground as it is.</summary>
        public void Shadow(Vector3 middle, float r, Ground ground, Vector3 up, Vector3 ahead, float size, float dark, float over, Shape shape)
        {
            if (dark <= 0.01f) return;
            const int n = 4;
            var right = Vector3.Cross(up, ahead);
            var at = new Vector3[(n + 1) * (n + 1)];
            for (int y = 0; y <= n; y++)
                for (int x = 0; x <= n; x++)
                {
                    var d = (up + (right * (x / (float)n - 0.5f) + ahead * (y / (float)n - 0.5f)) * (size / r)).normalized;
                    var on = middle + d * (r + ground.Height(d) + 0.12f + over);
                    at[y * (n + 1) + x] = on + (_eye - on).normalized * 0.25f;
                }
            var u = Cell(shape);
            const float deep = 0.5f;
            Color32 k = new Color(0.05f, 0.05f, 0.18f, dark);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    if (_n >= Most) return;
                    int i = _n++ * 4;
                    for (int q = 0; q < 4; q++)
                    {
                        int cx = x + q % 2, cy = y + q / 2;
                        _v[i + q] = new Corner { At = at[cy * (n + 1) + cx], Colour = k, Uv = new Vector3(u.x + Inset + (0.25f - 2f * Inset) * cx / n, u.y + deep * 4f * Inset + (deep - deep * 8f * Inset) * (1f - cy / (float)n), 0f) };
                    }
                }
        }

        public void End(Camera cam, int which)
        {
            foreach (var b in _bits)
            {
                float t = b.Age / b.Life;
                Color c = b.Colour;
                c.a *= b.Shape == Shape.Puff ? (1f - t) * (1f - t) * 0.85f : b.Shape == Shape.Star ? 1f : 1f - t * t;     // (a star shrinks away, it doesn't fade)
                Face(b.Shape, b.At, Mathf.Lerp(b.From, b.To, b.Shape == Shape.Puff ? 1f - (1f - t) * (1f - t) : t * t), c, b.Add == 1, b.Turn);
            }
            if (_n == 0) return;
            var m = _mesh[which];
            m.SetVertexBufferData(_v, 0, 0, _n * 4, 0, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontNotifyMeshUsers);
            m.SetSubMesh(0, new SubMeshDescriptor(0, _n * 6) { bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f), vertexCount = _n * 4 }, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            var p = new RenderParams(_material) { camera = cam, worldBounds = new Bounds(_eye, Vector3.one * 2000f), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            Graphics.RenderMesh(p, m, 0, Matrix4x4.identity);
        }
    }
}
