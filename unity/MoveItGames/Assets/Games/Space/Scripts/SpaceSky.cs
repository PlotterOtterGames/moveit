using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Space
{
    /// <summary>What the air is like where a camera is.</summary>
    public struct Weather
    {
        public Vector3 Up, Sun;
        /// <summary>How much air there is (1 down here, 0 out in space), the horizon's dip (radians).</summary>
        public float Air, Dip;
        public Color Low, High, SkyLight, SunLight;
    }

    /// <summary>The dome and the stars on it, and what the shaders know of the light, for each camera before it draws.</summary>
    public sealed class SpaceSky
    {
        readonly Weather[] _of = new Weather[2];
        readonly Camera[] _cams = new Camera[2];
        readonly Mesh _dome, _stars;
        static readonly int UpId = Shader.PropertyToID("_YjetUp"), SunId = Shader.PropertyToID("_YjetSun"), HazeId = Shader.PropertyToID("_YjetHaze"), DipId = Shader.PropertyToID("_YjetDip"),
            SkyLightId = Shader.PropertyToID("_YjetSkyLight"), SunLightId = Shader.PropertyToID("_YjetSunLight"), AirId = Shader.PropertyToID("_YjetAir"), HighId = Shader.PropertyToID("_YjetHigh");

        public SpaceSky(SpaceArt art, Transform parent)
        {
            _dome = Dome();
            _stars = Stars();
            Make("Sky", _dome, art.sky, parent);
            Make("Stars", _stars, art.stars, parent);
        }

        static void Make(string name, Mesh mesh, Material material, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public void Dispose() { Object.Destroy(_dome); Object.Destroy(_stars); }

        /// <summary>The night of a star system: deep blue, a little toward violet or toward teal (0..1), lighter low down, never black.</summary>
        public static void Night(float hue)
        {
            var high = Color.HSVToRGB(0.63f + 0.03f * Mathf.Sin(hue * 6.28f), 0.84f, 0.20f);
            var low = Color.HSVToRGB(0.60f + 0.055f * Mathf.Cos(hue * 6.28f), 0.74f, 0.43f);
            var a = high.linear; a.a = 1f;
            var b = low.linear; b.a = 1f;
            Shader.SetGlobalVector("_YjetNightHigh", a);
            Shader.SetGlobalVector("_YjetNightLow", b);
        }

        /// <summary>The night as it was (for whoever sets none).</summary>
        public static void NoNight() => Shader.SetGlobalVector("_YjetNightHigh", Vector4.zero);

        public void Watch(int i, Camera cam, in Weather w) { _cams[i] = cam; _of[i] = w; }

        /// <summary>Called as a camera is about to draw.</summary>
        public void Before(Camera cam)
        {
            for (int i = 0; i < 2; i++)
            {
                if (_cams[i] != cam || cam == null) continue;
                ref var w = ref _of[i];
                Shader.SetGlobalVector(UpId, new Vector4(w.Up.x, w.Up.y, w.Up.z, w.Air));
                Shader.SetGlobalVector(SunId, w.Sun);
                Shader.SetGlobalVector(DipId, new Vector4(Mathf.Sin(w.Dip), Mathf.Cos(w.Dip), 0f, 0f));
                Shader.SetGlobalVector(HazeId, new Vector4(36f, 1f / 125f, 0.70f, 0.26f));
                Shader.SetGlobalColor(SkyLightId, w.SkyLight.linear);
                Shader.SetGlobalColor(SunLightId, w.SunLight.linear);
                Shader.SetGlobalColor(AirId, w.Low.linear);
                Shader.SetGlobalColor(HighId, w.High.linear);
            }
        }

        /// <summary>A planet's own air from below: its horizon, and the deeper colour over it (chosen by eye: worked out from the horizon's, warm ones went grey).</summary>
        public static void Colours(World w, out Color low, out Color high)
        {
            static Color C(int rgb) => new Color((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
            (low, high) = w.Kind switch
            {
                PlanetKind.Home => (C(0x9ADBFF), C(0x2F7FE0)),
                PlanetKind.Continents => (C(0xA6E6FA), C(0x2C86D8)),
                PlanetKind.Ocean => (C(0x9FEBF2), C(0x1F7CD6)),
                PlanetKind.Desert => (C(0xFFE3B0), C(0x3F9BD0)),
                PlanetKind.Ice => (C(0xD3EEFF), C(0x4B7FDB)),
                PlanetKind.Lava => (C(0xFF9A5E), C(0x4A2150)),
                PlanetKind.Gas => (C(0xFFD9B8), C(0xA768B8)),
                PlanetKind.Jungle => (C(0xC4F2B4), C(0x2E95B4)),
                PlanetKind.Crystal => (C(0xE6C9FF), C(0x4B45C2)),
                PlanetKind.Crater => (C(0xAEB9E8), C(0x2B3277)),
                PlanetKind.Toxic => (C(0xE9F7A2), C(0x2F8E8C)),
                PlanetKind.Candy => (C(0xFFD3E4), C(0x7C8BEA)),
                _ => (C(0xFFDDE8), C(0x5B8DF0)),
            };
        }

        static Mesh Dome()
        {
            // finer round the horizon, wherever that is: an even ball of 26 x 40
            const int rows = 26, cols = 40;
            var v = new Vector3[(rows + 1) * (cols + 1)];
            var c = new Color32[v.Length];
            var t = new List<int>();
            for (int r = 0; r <= rows; r++)
                for (int k = 0; k <= cols; k++)
                {
                    float a = Mathf.PI * r / rows, b = 2f * Mathf.PI * k / cols;
                    int i = r * (cols + 1) + k;
                    v[i] = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    c[i] = new Color32(255, 255, 255, 255);
                    if (r < rows && k < cols) t.AddRange(new[] { i, i + 1, i + cols + 1, i + 1, i + cols + 2, i + cols + 1 });
                }
            var m = new Mesh { name = "Dome", vertices = v, colors32 = c, uv = new Vector2[v.Length] };
            m.SetTriangles(t, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            return m;
        }

        static Mesh Stars()
        {
            // most of them small and quiet, few bright: no sprinkling
            var rng = new System.Random(20261224);
            float R() => (float)rng.NextDouble();
            const int n = 2300;
            var v = new Vector3[n * 4];
            var c = new Color32[n * 4];
            var u = new Vector2[n * 4];
            var t = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                float y = R() * 2f - 1f, a = R() * 6.2832f, r = Mathf.Sqrt(1f - y * y);
                var d = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
                // half of them in one wide band across the night, small ones
                bool band = i % 2 == 0;
                if (band) d = (Quaternion.Euler(38f, 20f, 0f) * new Vector3(Mathf.Cos(a), (R() + R() + R() - 1.5f) * 0.30f, Mathf.Sin(a))).normalized;
                var s = Globe.Side(d);
                var up = Vector3.Cross(d, s);
                float big = Mathf.Pow(R(), 5f) * (band ? 0.35f : 1f), size = 0.0017f + 0.0046f * big;
                var tint = Color.Lerp(new Color(0.78f, 0.86f, 1f), new Color(1f, 0.93f, 0.80f), R()) * (0.50f + 0.50f * big);
                tint.a = R();
                for (int k = 0; k < 4; k++)
                {
                    float x = k % 2 * 2 - 1, z = k / 2 * 2 - 1;
                    v[i * 4 + k] = d + (s * x + up * z) * size;
                    c[i * 4 + k] = tint;
                    u[i * 4 + k] = new Vector2(x, z);
                }
                int q = i * 6, p = i * 4;
                t[q] = p; t[q + 1] = p + 2; t[q + 2] = p + 1; t[q + 3] = p + 1; t[q + 4] = p + 2; t[q + 5] = p + 3;
            }
            var m = new Mesh { name = "Stars", vertices = v, colors32 = c, uv = u, triangles = t };
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            return m;
        }
    }
}
