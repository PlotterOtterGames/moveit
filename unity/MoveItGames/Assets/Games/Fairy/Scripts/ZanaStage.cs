using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Fairy
{
    /// <summary>
    /// The garden as it is seen: three rendered pictures of the magic wood (dusk, night, dawn; art/zana/garden.py), each with what stands before everybody as a picture of its
    /// own, on a grid whose leaves and grass the wind moves; and the hour's light for everybody in it. The camera stands where the picture was
    /// taken from; coming nearer (<see cref="Look"/>) moves the picture and the things in it as one.
    /// </summary>
    public sealed class ZanaStage
    {
        // art/zana/garden.py's camera; its pictures are 2240 x 1080 (the screen shows their middle)
        const float Distance = 7.8f, Eye = 1.70f, Pitch = 3.8f, Fov = 28f, Wide = 2240f / 1080f;
        const int BallSize = 96;
        /// <summary>The garden's grid.</summary>
        public const int Across = 44, Down = 24;

        readonly Camera _cam;
        readonly ZanaKit _kit;
        readonly Material _back, _front, _nextBack, _nextFront;
        readonly MeshRenderer _nextBackShown, _nextFrontShown;
        readonly Mesh _grid, _frontGrid;
        readonly Texture2D _ball;
        readonly Color32[] _light;
        readonly Color32[] _mixed = new Color32[BallSize * BallSize];
        Hour _hour, _next;
        float _turn = 1f, _turnSeconds = 1f;
        Vector2 _at, _to;
        float _near = 1f, _nearTo = 1f, _shake, _shakeT;
        static readonly int View = Shader.PropertyToID("_ZanaView"), WideId = Shader.PropertyToID("_ZanaWide"), Ball = Shader.PropertyToID("_ZanaBall"), Alpha = Shader.PropertyToID("_Alpha"), Main = Shader.PropertyToID("_MainTex");

        /// <summary>The screen's width at a height of 1080.</summary>
        public float Width { get; private set; } = 1920f;

        public ZanaStage(Camera cam, ZanaKit kit, Transform parent)
        {
            _cam = cam;
            _kit = kit;
            cam.transform.SetPositionAndRotation(new Vector3(0f, Eye, -Distance), Quaternion.Euler(Pitch, 0f, 0f));
            cam.fieldOfView = Fov;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 60f;
            _grid = Grid(null);
            _frontGrid = Grid(kit.frontCells);
            _back = Plate("Back", (int)RenderQueue.Background, false, out _);
            _nextBack = Plate("Next back", (int)RenderQueue.Background + 1, true, out _nextBackShown);
            _front = Plate("Front", (int)RenderQueue.Transparent + 10, true, out _);
            _nextFront = Plate("Next front", (int)RenderQueue.Transparent + 11, true, out _nextFrontShown);
            _light = kit.light.GetPixels32();
            _ball = new Texture2D(BallSize, BallSize, TextureFormat.RGBA32, false, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Zana light" };
            Shader.SetGlobalTexture(Ball, _ball);
            Show(Hour.Dusk);
            Tick(0f);
        }

        Material Plate(string name, int queue, bool over, out MeshRenderer shown)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_cam.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = name.EndsWith("ront") ? _frontGrid : _grid;
            shown = go.AddComponent<MeshRenderer>();
            var m = new Material(_kit.plate) { renderQueue = queue };
            m.SetFloat("_Src", (float)(over ? BlendMode.SrcAlpha : BlendMode.One));
            m.SetFloat("_Dst", (float)(over ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            shown.sharedMaterial = m;
            ZanaKit.Plain(shown);
            return m;
        }

        /// <summary>The grid, -1 .. 1; at its corners how much the wind moves the picture there: crowns, flowers and the lawn's, not the trunks and the far country.</summary>
        static Mesh Grid(bool[] only)
        {
            const int nx = Across, ny = Down;
            var v = new Vector3[(nx + 1) * (ny + 1)];
            var uv = new Vector2[v.Length];
            var c = new Color[v.Length];
            var t = new List<int>(nx * ny * 6);
            for (int j = 0, k = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++, k++)
                {
                    float x = (float)i / nx, y = (float)j / ny;
                    v[k] = new Vector3(x * 2f - 1f, y * 2f - 1f, 0f);
                    uv[k] = new Vector2(x, y);
                    // (what stands where in the picture: art/zana/garden.py)
                    float crowns = Mathf.Clamp01((y - 0.80f) / 0.08f) * Mathf.Max(Mathf.Clamp01((0.46f - x) / 0.10f), Mathf.Clamp01((x - 0.74f) / 0.06f));
                    float flowers = Mathf.Clamp01((0.62f - y) / 0.10f) * Mathf.Clamp01((y - 0.26f) / 0.08f) * 0.6f * Mathf.Max(Mathf.Clamp01((0.13f - x) / 0.04f), Mathf.Clamp01((x - 0.79f) / 0.05f));
                    float lawn = Mathf.Clamp01((0.32f - y) / 0.10f) * 0.5f;
                    float edge = Mathf.Min(1f, Mathf.Min(Mathf.Min(x, 1f - x), Mathf.Min(y, 1f - y)) * 24f);  // nothing from outside of the picture
                    c[k] = new Color(Mathf.Max(crowns, Mathf.Max(flowers, lawn)) * edge, 0f, 0f, 1f);
                }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    if (only != null && only.Length == nx * ny && !only[j * nx + i]) continue;
                    int a = j * (nx + 1) + i, b = a + nx + 1;
                    t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            var m = new Mesh { name = "Zana garden", vertices = v, uv = uv, colors = c, triangles = t.ToArray(), bounds = new Bounds(Vector3.zero, Vector3.one * 1000f) };
            return m;
        }

        /// <summary>This hour at once.</summary>
        public void Show(Hour h)
        {
            _hour = _next = h;
            _turn = 1f;
            _back.SetTexture(Main, _kit.back[(int)h]);
            _front.SetTexture(Main, _kit.front[(int)h]);
            _front.SetFloat(Alpha, 1f);
            _nextBackShown.enabled = _nextFrontShown.enabled = false;
            Light(1f);
        }

        /// <summary>The hour turns into the next one over so many seconds.</summary>
        public void Turn(Hour h, float seconds)
        {
            if (h == _next) return;
            if (_turn < 1f) Show(_next);
            _next = h;
            _turn = 0f;
            _turnSeconds = seconds;
            _nextBack.SetTexture(Main, _kit.back[(int)h]);
            _nextFront.SetTexture(Main, _kit.front[(int)h]);
            _nextBackShown.enabled = _nextFrontShown.enabled = true;
        }

        void Light(float t)
        {
            int a = (int)_hour * BallSize, b = (int)_next * BallSize, w = BallSize * 3;
            for (int y = 0; y < BallSize; y++)
                for (int x = 0; x < BallSize; x++)
                    _mixed[y * BallSize + x] = t >= 1f ? _light[y * w + b + x] : Color32.Lerp(_light[y * w + a + x], _light[y * w + b + x], t);
            _ball.SetPixels32(_mixed);
            _ball.Apply(false);
        }

        /// <summary>Goes to look at a point of the picture (pixels of a 1080 screen from its middle, y up), so much nearer.</summary>
        public void Look(Vector2 at, float near, bool cut = false)
        {
            _to = at;
            _nearTo = Mathf.Max(1f, near);
            if (!cut) return;
            _at = _to;
            _near = _nearTo;
        }

        public void Shake(float much) => _shake = Mathf.Max(_shake, much);

        public void Tick(float dt)
        {
            Width = GameHud.Height * Screen.width / Mathf.Max(1, Screen.height);
            float e = 1f - Mathf.Exp(-dt / 0.45f);
            _at = Vector2.Lerp(_at, _to, e);
            _near = Mathf.Lerp(_near, _nearTo, e);
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 3.2f);
            _shakeT += dt;
            var p = new Vector2(_at.x / (Width * 0.5f), _at.y / 540f);
            p += new Vector2(Mathf.Sin(_shakeT * 61f), Mathf.Sin(_shakeT * 47f + 1f)) * (_shake * _shake * 0.012f);
            // (never past the picture's edge)
            float half = Wide / (Width / 1080f), z = _near * (1f + 0.012f * Mathf.Min(1f, _shake * 3f));
            p.x = Mathf.Clamp(p.x, -Mathf.Max(0f, half - 1f / z), Mathf.Max(0f, half - 1f / z));
            p.y = Mathf.Clamp(p.y, -(1f - 1f / z), 1f - 1f / z);
            Shader.SetGlobalVector(View, new Vector4(p.x, p.y, z, half));
            Shader.SetGlobalFloat(WideId, Width);
            _cam.ResetProjectionMatrix();
            // in clip space: x' = z * (x - p.x * w), as the picture's own corners
            var by = Matrix4x4.identity;
            by.m00 = by.m11 = z;
            by.m03 = -z * p.x;
            by.m13 = -z * p.y;
            _cam.projectionMatrix = by * _cam.projectionMatrix;
            if (_turn >= 1f) return;
            _turn = Mathf.Min(1f, _turn + dt / _turnSeconds);
            float k = Mathf.SmoothStep(0f, 1f, _turn);
            if (_turn >= 1f) { Show(_next); return; }
            _nextBack.SetFloat(Alpha, k);
            _nextFront.SetFloat(Alpha, k);
            _front.SetFloat(Alpha, 1f - k * k);
            Light(k);
        }

        /// <summary>A point of the garden on the screen (1080 high, y down).</summary>
        public Vector2 Px(Vector3 world)
        {
            var p = _cam.WorldToViewportPoint(world);
            return new Vector2(p.x * Width, (1f - p.y) * GameHud.Height);
        }

        /// <summary>Pixels a metre at that depth.</summary>
        public float Scale(Vector3 world) => 540f * _near / (Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) * Mathf.Max(1f, _cam.WorldToViewportPoint(world).z));

        /// <summary>The point at depth z that a point of the screen shows.</summary>
        public Vector3 World(Vector2 px, float z)
        {
            var ray = _cam.ViewportPointToRay(new Vector3(px.x / Width, 1f - px.y / GameHud.Height, 0f));
            return ray.origin + ray.direction * ((z - ray.origin.z) / Mathf.Max(0.05f, ray.direction.z));
        }

        public void Destroy()
        {
            foreach (var m in new[] { _back, _front, _nextBack, _nextFront }) Object.Destroy(m);
            Object.Destroy(_grid);
            Object.Destroy(_frontGrid);
            Object.Destroy(_ball);
            if (_cam != null) _cam.ResetProjectionMatrix();
        }
    }
}
