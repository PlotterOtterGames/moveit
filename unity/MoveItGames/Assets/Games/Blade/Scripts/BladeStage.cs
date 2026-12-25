using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>
    /// Where Dueli! happens (art/blade/field.py): an open field, two old cherry trees facing each other over long grass in the wind, a trodden
    /// way between them. The light is painted into the models; here the day's tint and the wind's clock are set. The two halves of the field
    /// are a mesh each: from behind a duellist only one of them is drawn.
    /// </summary>
    public sealed class BladeStage
    {
        readonly Transform _root;
        readonly float[] _stir = new float[2];
        float _clock;
        BladeLooks.Day _day;

        /// <summary>Toward the sun (art/blade/field.py SUN).</summary>
        public static readonly Vector3 Sun = new Vector3(-0.60f, 0.60f, -0.40f);
        /// <summary>The way the wind goes.</summary>
        public static readonly Vector3 Wind = new Vector3(1f, 0f, 0.1f);
        static readonly int TintId = Shader.PropertyToID("_BladeTint"), HazeId = Shader.PropertyToID("_BladeHaze"), SunId = Shader.PropertyToID("_BladeSun"), ClockId = Shader.PropertyToID("_BladeClock"), StirId = Shader.PropertyToID("_BladeStir"),
            SkyLowId = Shader.PropertyToID("_BladeSkyLow"), SkyHighId = Shader.PropertyToID("_BladeSkyHigh"), CloudDarkId = Shader.PropertyToID("_BladeCloudDark"), CloudLightId = Shader.PropertyToID("_BladeCloudLight");

        public BladeStage(BladeKit kit, Transform parent)
        {
            _root = new GameObject("Stage").transform;
            _root.SetParent(parent, false);
            kit.Put(kit.field, "Ground", _root, kit.ground);
            kit.Put(kit.field, "Front", _root, kit.grass);
            kit.Put(kit.field, "Back", _root, kit.grass);
            kit.Put(kit.field, "Far", _root, kit.far);
            Dome(kit.sky);
            Light(0);
        }

        /// <summary>The time of day (<see cref="BladeLooks.Days"/>).</summary>
        public void Light(int day)
        {
            _day = BladeLooks.Days[Mathf.Clamp(day, 0, BladeLooks.Days.Length - 1)];
            Shader.SetGlobalColor(TintId, _day.Tint);
            var h = _day.Haze.linear;
            Shader.SetGlobalVector(HazeId, new Vector4(h.r, h.g, h.b, 0f));   // (the haze is painted already)
            Shader.SetGlobalVector(SunId, Sun.normalized);
            Shader.SetGlobalColor(SkyLowId, _day.SkyLow);
            Shader.SetGlobalColor(SkyHighId, _day.SkyHigh);
            Shader.SetGlobalColor(CloudDarkId, _day.CloudDark);
            Shader.SetGlobalColor(CloudLightId, _day.CloudLight);
        }
        public Color Tint => _day.Tint;

        /// <summary>Somebody runs into the tree behind duellist <paramref name="who"/>, this hard (0..1).</summary>
        public void Stir(int who, float hard) => _stir[who] = Mathf.Max(_stir[who], hard);

        /// <summary>The middle of a tree's crown.</summary>
        public static Vector3 Crown(int who) => new Vector3(0f, 2.55f, who == 0 ? -BladeRules.TreeAt : BladeRules.TreeAt);

        public void Step(float dt)
        {
            _clock += dt;
            for (int i = 0; i < 2; i++) _stir[i] *= Mathf.Exp(-dt * 3.2f);
            Shader.SetGlobalFloat(ClockId, _clock);
            Shader.SetGlobalVector(StirId, new Vector4(_stir[0], _stir[1], BladeRules.TreeAt, 0f));
        }

        void Dome(Material material)
        {
            const int n = 32, m = 7;
            var at = new Vector3[(n + 1) * m];
            var uv = new Vector2[at.Length];
            var tri = new int[n * (m - 1) * 6];
            float[] up = { -12f, 0f, 9f, 20f, 34f, 52f, 90f };
            for (int i = 0; i < m; i++)
                for (int j = 0; j <= n; j++)
                {
                    float a = 2f * Mathf.PI * j / n, e = up[i] * Mathf.Deg2Rad;
                    at[i * (n + 1) + j] = new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e)) * 50f;
                    uv[i * (n + 1) + j] = new Vector2((float)j / n + 0.13f, Mathf.Clamp(up[i], 0f, 90f) / 60f);
                }
            int k = 0;
            for (int i = 0; i < m - 1; i++)
                for (int j = 0; j < n; j++)
                {
                    int p = i * (n + 1) + j;
                    tri[k++] = p; tri[k++] = p + n + 1; tri[k++] = p + 1;
                    tri[k++] = p + 1; tri[k++] = p + n + 1; tri[k++] = p + n + 2;
                }
            var mesh = new Mesh { name = "Sky", vertices = at, uv = uv, triangles = tri, bounds = new Bounds(Vector3.zero, Vector3.one * 100000f) };
            var go = new GameObject("Sky");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            BladeKit.Plain(r);
        }
    }
}
