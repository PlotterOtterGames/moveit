using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Iks
{
    /// <summary>Pictures of a sheet as one mesh, one draw (booth pixels, y down).</summary>
    public sealed class IksSprites
    {
        readonly Mesh _mesh;
        readonly Material _material;
        readonly List<Vector3> _v = new List<Vector3>(512);
        readonly List<Color32> _c = new List<Color32>(512);
        readonly List<Vector3> _uv = new List<Vector3>(512);
        readonly List<int> _t = new List<int>(768);

        public Mesh Mesh => _mesh;
        public Material Material => _material;

        public IksSprites(Material material, Texture sheet, string name, Transform parent, int order)
        {
            _mesh = new Mesh { name = name };
            _mesh.MarkDynamic();
            _material = new Material(material);
            _material.SetTexture("_MainTex", sheet);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            IksKit.Plain(go, _mesh, _material, order);
        }

        public void Destroy()
        {
            Object.Destroy(_mesh);
            Object.Destroy(_material);
        }

        public void Begin()
        {
            _v.Clear();
            _c.Clear();
            _uv.Clear();
            _t.Clear();
        }

        public void End()
        {
            _mesh.Clear();
            if (_v.Count == 0) return;
            _mesh.SetVertices(_v);
            _mesh.SetColors(_c);
            _mesh.SetUVs(0, _uv);
            _mesh.SetTriangles(_t, 0, false);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
        }

        static Color32 With(Color c, float alpha) { c.a *= Mathf.Clamp01(alpha); return c; }

        /// <summary>A picture round its middle. turn: degrees, clockwise. light: 1 = added as light.</summary>
        public void Put(in Pic p, Vector2 at, float size, float alpha = 1f, float turn = 0f, Color? tint = null, float light = 0f, float wide = 1f, float high = 1f)
        {
            if (alpha <= 0.004f || size <= 0.004f) return;
            float w = p.W * size * wide * 0.5f, h = p.H * size * high * 0.5f, a = turn * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            Vector3 P(float x, float y) => new Vector3(at.x + x * w * ca - y * h * sa, at.y + x * w * sa + y * h * ca);
            Quad(P(-1, -1), P(1, -1), P(1, 1), P(-1, 1), p.Uv, With(tint ?? Color.white, alpha), light);
        }

        /// <summary>A part of a picture that is all of the texture (the lamps).</summary>
        public void Part(Rect at, Rect uv, float alpha, float light = 0f) =>
            Quad(new Vector3(at.xMin, at.yMin), new Vector3(at.xMax, at.yMin), new Vector3(at.xMax, at.yMax), new Vector3(at.xMin, at.yMax), uv, With(Color.white, alpha), light);

        /// <summary>One colour, all over a rectangle.</summary>
        public void Fill(Rect at, Color colour)
        {
            var m = IksSheet.White.Uv.center;
            Part2(at, new Rect(m.x, m.y, 0f, 0f), colour);
        }

        void Part2(Rect at, Rect uv, Color colour) =>
            Quad(new Vector3(at.xMin, at.yMin), new Vector3(at.xMax, at.yMin), new Vector3(at.xMax, at.yMax), new Vector3(at.xMin, at.yMax), uv, With(colour, 1f), 0f);

        /// <summary>A thick line with round ends, one colour (the body where there is no camera).</summary>
        public void Limb(Vector2 a, Vector2 b, float r, Color colour)
        {
            var uv = new Rect(IksSheet.White.Uv.center, Vector2.zero);
            Color32 c = colour;
            Vector2 d = b - a;
            float l = d.magnitude, start = l < 1e-3f ? 0f : Mathf.Atan2(d.y, d.x);
            const int N = 9;
            int k = _v.Count;
            for (int i = 0; i < 2 * N; i++)
            {
                bool far = i < N;
                float t = start - Mathf.PI * 0.5f + Mathf.PI * (far ? i : i - 1) / (N - 1);
                _v.Add((far ? b : a) + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * r);
                _c.Add(c);
                _uv.Add(new Vector3(uv.x, uv.y, 0f));
                if (i >= 2) { _t.Add(k); _t.Add(k + i - 1); _t.Add(k + i); }
            }
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect uv, Color32 colour, float light)
        {
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (int k = 0; k < 4; k++) _c.Add(colour);
            _uv.Add(new Vector3(uv.xMin, uv.yMax, light)); _uv.Add(new Vector3(uv.xMax, uv.yMax, light)); _uv.Add(new Vector3(uv.xMax, uv.yMin, light)); _uv.Add(new Vector3(uv.xMin, uv.yMin, light));
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
        }

        const float Overlap = 14f;

        /// <summary>A number with its middle at a point.</summary>
        public void Number(int value, Vector2 at, float size, float alpha = 1f)
        {
            string s = value.ToString();
            float x = at.x - Wide(value, size) * 0.5f;
            foreach (char c in s)
            {
                var d = IksSheet.Digits[c - '0'];
                Put(d, new Vector2(x + d.W * size * 0.5f, at.y), size, alpha);
                x += (d.W - Overlap) * size;
            }
        }

        public static float Wide(int value, float size)
        {
            float w = Overlap;
            foreach (char c in value.ToString()) w += IksSheet.Digits[c - '0'].W - Overlap;
            return w * size;
        }
    }
}
