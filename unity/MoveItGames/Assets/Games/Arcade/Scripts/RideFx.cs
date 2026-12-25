using System.Collections.Generic;
using MoveIt.Games.Volley;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Arcade
{
    /// <summary>
    /// What flies about: bits of a balloon, paper after a board, pieces of foam, drops of the sea, streaks of wind when it goes fast. Coloured triangles in one mesh made anew every frame: one
    /// draw. The car is quick, so what bursts at it flies along with it for a moment, else nobody would see it.
    /// </summary>
    public sealed class RideFx
    {
        enum Shape { Shard, Ring, Paper, Drop, Foam, Wind, Star }

        struct Bit
        {
            public Shape Shape;
            public Vector3 At, Go;
            public float Age, Life, Size, Angle, Spin, Pull, Slow;
            public Color32 Colour;
        }

        readonly Mesh _mesh;
        readonly List<Vector3> _at = new List<Vector3>(2048);
        readonly List<Color32> _colours = new List<Color32>(2048);
        readonly List<Vector2> _glow = new List<Vector2>(2048);
        readonly List<ushort> _corners = new List<ushort>(4096);
        readonly List<Bit> _bits = new List<Bit>(256);
        Vector3 _right, _up, _ahead, _eye;
        float _wind;

        public RideFx(Transform parent, Material material)
        {
            _mesh = new Mesh { name = "Effects", indexFormat = IndexFormat.UInt16 };
            _mesh.MarkDynamic();
            RideKit.Put("Effects", _mesh, material, parent);
        }
        public void Destroy() => Object.Destroy(_mesh);
        public void Clear() => _bits.Clear();
        public int Flying => _bits.Count;

        static float R(float a, float b) => Random.Range(a, b);
        static Vector3 Ball() => Random.onUnitSphere;
        static Color32 Mixed(Color c, float white) => Color.Lerp(c, Color.white, white);

        public void Pop(Vector3 at, Vector3 go, Color colour, float size = 1f)
        {
            _bits.Add(new Bit { Shape = Shape.Ring, At = at, Go = go, Life = 0.16f, Size = 0.50f * size, Colour = new Color32(255, 255, 255, 230) });
            int n = size > 1.3f ? 22 : 12;
            for (int i = 0; i < n; i++)
            {
                var d = Ball();
                _bits.Add(new Bit { Shape = Shape.Shard, At = at + d * 0.13f * size, Go = go * 0.94f + d * R(1.6f, 4.2f) * size, Life = R(0.30f, 0.55f), Size = R(0.05f, 0.105f) * size, Angle = R(0f, 360f), Spin = R(-700f, 700f), Pull = 7f, Slow = 2.2f, Colour = Mixed(colour, i % 4 == 0 ? 0.45f : 0f) });
            }
            for (int i = 0; i < 3; i++)
                _bits.Add(new Bit { Shape = Shape.Star, At = at, Go = go + Ball() * R(1.0f, 2.2f), Life = R(0.28f, 0.42f), Size = R(0.06f, 0.11f) * size, Angle = R(0f, 72f), Spin = R(-200f, 200f), Slow = 2f, Colour = new Color32(255, 236, 150, 255) });
        }

        static readonly Color32[] Papers = { new Color32(244, 96, 79, 255), new Color32(255, 201, 60, 255), new Color32(47, 181, 172, 255), new Color32(77, 178, 240, 255), new Color32(255, 255, 255, 255) };
        public void Paper(Vector3 at, Vector3 go, Vector3 right, Vector3 up, int count, float keeps = 0.86f)
        {
            for (int i = 0; i < count; i++)
                _bits.Add(new Bit { Shape = Shape.Paper, At = at + right * R(-1.7f, 1.7f) + up * R(0.2f, 1.5f), Go = go * R(keeps - 0.1f, keeps + 0.1f) + Ball() * R(0.4f, 1.8f) + up * R(0.2f, 1.6f), Life = R(0.7f, 1.5f), Size = R(0.030f, 0.055f), Angle = R(0f, 360f), Spin = R(-500f, 500f), Pull = 2.2f, Slow = 0.7f, Colour = Papers[i % Papers.Length] });
        }

        public void Foam(Vector3 at, Vector3 go, Vector3 right, Vector3 up)
        {
            for (int i = 0; i < 20; i++)
            {
                var o = right * R(-0.7f, 0.7f) + up * R(-0.6f, 0.8f);
                _bits.Add(new Bit { Shape = Shape.Foam, At = at + o, Go = go * R(0.80f, 1.05f) + o * R(1.5f, 3.4f) + up * R(1f, 3.5f), Life = R(0.7f, 1.2f), Size = R(0.07f, 0.19f), Angle = R(0f, 360f), Spin = R(-400f, 400f), Pull = 8f, Colour = i % 4 == 0 ? new Color32(255, 243, 220, 255) : new Color32(255, 201, 60, 255) });
            }
        }

        /// <summary>The car goes through the water: a sheet of drops on both sides.</summary>
        public void Splash(Vector3 at, Vector3 go, Vector3 right, float much)
        {
            int n = Mathf.RoundToInt(much * R(2f, 4f));
            for (int i = 0; i < n; i++)
            {
                float s = i % 2 == 0 ? -1f : 1f;
                _bits.Add(new Bit { Shape = Shape.Drop, At = at + right * (s * R(0.9f, 1.3f)), Go = go * R(0.55f, 0.85f) + right * (s * R(1.5f, 4.2f)) + Vector3.up * R(2.0f, 5.2f), Life = R(0.45f, 0.8f), Size = R(0.03f, 0.085f), Pull = 11f, Colour = i % 3 == 0 ? new Color32(255, 255, 255, 240) : new Color32(190, 238, 250, 225) });
            }
        }

        // ---- drawn

        public void Step(float dt, Camera camera, Vector3 carGo, float speed)
        {
            var t = camera.transform;
            _eye = t.position; _right = t.right; _up = t.up; _ahead = t.forward;
            // the wind: thin streaks past the eye, more the faster it goes
            _wind += dt * Mathf.InverseLerp(9.5f, 17f, speed) * 26f;
            while (_wind > 1f)
            {
                _wind -= 1f;
                float a = R(0f, 6.283f), r = R(2.6f, 5.0f);
                _bits.Add(new Bit { Shape = Shape.Wind, At = _eye + _ahead * R(9f, 16f) + (_right * Mathf.Cos(a) * 1.5f + _up * Mathf.Sin(a)) * r, Go = -carGo * 0.35f, Life = 0.5f, Size = R(0.010f, 0.018f), Colour = new Color32(255, 255, 255, 105) });
            }
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                b.Age += dt;
                if (b.Age >= b.Life) { _bits[i] = _bits[_bits.Count - 1]; _bits.RemoveAt(_bits.Count - 1); continue; }
                b.Go.y -= b.Pull * dt;
                if (b.Slow > 0f) b.Go = Vector3.Lerp(b.Go, carGo * 0.8f, 1f - Mathf.Exp(-b.Slow * dt));
                b.At += b.Go * dt;
                b.Angle += b.Spin * dt;
                _bits[i] = b;
            }
            _at.Clear(); _colours.Clear(); _glow.Clear(); _corners.Clear();
            foreach (var b in _bits) Draw(b);
            _mesh.Clear();
            if (_at.Count == 0) return;
            _mesh.SetVertices(_at);
            _mesh.SetColors(_colours);
            _mesh.SetUVs(0, _glow);
            _mesh.SetTriangles(_corners, 0, false);
            _mesh.bounds = new Bounds(_eye, Vector3.one * 400f);
        }

        int Corner(Vector3 at, Color32 c, float glow = 0f) { _at.Add(at); _colours.Add(c); _glow.Add(new Vector2(glow, 0f)); return _at.Count - 1; }
        void Tri(int a, int b, int c) { _corners.Add((ushort)a); _corners.Add((ushort)b); _corners.Add((ushort)c); }

        void Draw(Bit b)
        {
            if (_at.Count > 60000) return;
            float k = b.Age / b.Life, left = 1f - k;
            var c = b.Colour;
            switch (b.Shape)
            {
                case Shape.Ring:
                {
                    float r = b.Size * (0.35f + 0.9f * k), w = b.Size * 0.20f * left;
                    c.a = (byte)(c.a * left);
                    int o = _at.Count;
                    for (int i = 0; i < 18; i++)
                    {
                        float a = i * Mathf.PI / 9f;
                        var d = _right * Mathf.Cos(a) + _up * Mathf.Sin(a);
                        Corner(b.At + d * r, c); Corner(b.At + d * (r + w), c);
                    }
                    for (int i = 0; i < 18; i++) { int p = o + 2 * i, q = o + 2 * ((i + 1) % 18); Tri(p, p + 1, q); Tri(q, p + 1, q + 1); }
                    break;
                }
                case Shape.Star:
                {
                    int o = Corner(b.At, c);
                    float s = b.Size * Mathf.Min(1f, left * 2.5f);
                    for (int i = 0; i < 10; i++)
                    {
                        float a = (b.Angle + 36f * i) * Mathf.Deg2Rad, r = s * (i % 2 == 0 ? 1f : 0.45f);
                        Corner(b.At + (_right * Mathf.Cos(a) + _up * Mathf.Sin(a)) * r, c);
                    }
                    for (int i = 0; i < 10; i++) Tri(o, o + 1 + i, o + 1 + (i + 1) % 10);
                    break;
                }
                case Shape.Foam:
                {
                    // a little block that turns
                    var q = Quaternion.AngleAxis(b.Angle, new Vector3(0.5f, 0.7f, 0.5f));
                    float s = b.Size * Mathf.Min(1f, left * 4f);
                    Vector3 x = q * Vector3.right * s, y = q * Vector3.up * s, z = q * Vector3.forward * s;
                    void Face(Vector3 n, Vector3 u, Vector3 v)
                    {
                        if (Vector3.Dot(n, _eye - b.At) < 0f) n = -n;
                        float lit = 0.74f + 0.26f * Mathf.Clamp01(n.normalized.y * 0.6f + 0.5f);
                        var d = new Color32((byte)(b.Colour.r * lit), (byte)(b.Colour.g * lit), (byte)(b.Colour.b * lit), 255);
                        int o = Corner(b.At + (n - u - v) * 0.5f, d); Corner(b.At + (n + u - v) * 0.5f, d); Corner(b.At + (n + u + v) * 0.5f, d); Corner(b.At + (n - u + v) * 0.5f, d);
                        Tri(o, o + 1, o + 2); Tri(o, o + 2, o + 3);
                    }
                    Face(x, y, z); Face(y, z, x); Face(z, x, y);
                    break;
                }
                case Shape.Wind:
                {
                    var way = b.Go.normalized;
                    var side = Vector3.Cross(way, b.At - _eye).normalized * b.Size;
                    c.a = (byte)(c.a * Mathf.Sin(Mathf.PI * k));
                    var clear = c; clear.a = 0;
                    int o = Corner(b.At - way * 1.1f, clear); Corner(b.At + side, c); Corner(b.At - side, c); Corner(b.At + way * 1.1f, clear);
                    Tri(o, o + 1, o + 2); Tri(o + 1, o + 3, o + 2);
                    break;
                }
                case Shape.Drop:
                {
                    float s = b.Size * Mathf.Min(1f, left * 3f);
                    var way = b.Go.normalized * s * 1.5f;
                    var side = Vector3.Cross(way, b.At - _eye).normalized * s * 0.62f;
                    int o = Corner(b.At + way * 0.7f, c); Corner(b.At + side, c); Corner(b.At - way * 1.4f, c); Corner(b.At - side, c);
                    Tri(o, o + 1, o + 2); Tri(o, o + 2, o + 3);
                    break;
                }
                default:
                {
                    // rubber and paper: they turn over as they fly
                    float s = b.Size * Mathf.Min(1f, left * 3f), a = b.Angle * Mathf.Deg2Rad, flat = b.Shape == Shape.Paper ? Mathf.Cos(b.Angle * 0.031f) : 1f;
                    Vector3 u = (_right * Mathf.Cos(a) + _up * Mathf.Sin(a)) * s, v = (_up * Mathf.Cos(a) - _right * Mathf.Sin(a)) * s * flat;
                    if (b.Shape == Shape.Paper)
                    {
                        int o = Corner(b.At - u - v * 0.7f, c); Corner(b.At + u - v * 0.7f, c); Corner(b.At + u + v * 0.7f, c); Corner(b.At - u + v * 0.7f, c);
                        Tri(o, o + 1, o + 2); Tri(o, o + 2, o + 3);
                    }
                    else
                    {
                        int o = Corner(b.At - u, c); Corner(b.At + v * 0.7f, c); Corner(b.At + u * 1.1f + v * 0.2f, c); Corner(b.At - v * 0.55f + u * 0.2f, c);
                        Tri(o, o + 1, o + 2); Tri(o, o + 2, o + 3);
                    }
                    break;
                }
            }
        }
    }
}
