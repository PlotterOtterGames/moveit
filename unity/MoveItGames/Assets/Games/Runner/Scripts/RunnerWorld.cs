using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Runner
{
    /// <summary>What the scene builder wires in.</summary>
    [Serializable]
    public sealed class RunnerArt
    {
        [Tooltip("art/vrapo's models, the light painted in (Vrapo.fbx)")] public GameObject kit;
        [Tooltip("Tundu/VrapoPlace, _PACKED: the stretches")] public Material place;
        [Tooltip("Tundu/VrapoPlace: a thing on the path, what's far away")] public Material thing;
        [Tooltip("Tundu/VrapoGround: the floor")] public Material ground;
        [Tooltip("Tundu/VrapoShade: the shade under what stands on the path")] public Material shade;
        [Tooltip("Tundu/VrapoPlace, instanced: the eggs")] public Material eggs;
        [Tooltip("Tundu/VrapoSky")] public Material sky;
        [Tooltip("tools/vrapo/hud.py's sheet")] public Texture2D sheet;
    }

    /// <summary>One hour of the valley's day: what the sky gives, what the sun gives, what the distance fades into (the warm air, then the blue far away),
    /// the top of the sky.</summary>
    public readonly struct Hour
    {
        public readonly Color Sky, Sun, Haze, Far, Top, Tint;
        public readonly float Night;

        public Hour(string sky, string sun, string haze, string far, string top, string tint, float night = 0f)
        {
            Sky = Of(sky); Sun = Of(sun); Haze = Of(haze); Far = Of(far); Top = Of(top); Tint = Of(tint);
            Night = night;
        }

        Hour(Color sky, Color sun, Color haze, Color far, Color top, Color tint, float night) { Sky = sky; Sun = sun; Haze = haze; Far = far; Top = top; Tint = tint; Night = night; }

        static Color Of(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c.linear; }

        public static Hour Lerp(in Hour a, in Hour b, float t) => new Hour(Color.Lerp(a.Sky, b.Sky, t), Color.Lerp(a.Sun, b.Sun, t), Color.Lerp(a.Haze, b.Haze, t), Color.Lerp(a.Far, b.Far, t), Color.Lerp(a.Top, b.Top, t),
                                                                          Color.Lerp(a.Tint, b.Tint, t), Mathf.Lerp(a.Night, b.Night, t));

        public static readonly Hour[] Day =
        {
            new Hour("#A9B6E0", "#F2D6A4", "#F6E6D6", "#C3D8F2", "#5BA4EA", "#FFFFFF"),            // the morning
            new Hour("#A6BCE8", "#F2E0BE", "#E0EEFA", "#B6D4F4", "#3D90E6", "#FFFFFF"),            // the day
            new Hour("#AFA4CE", "#FFC07C", "#FFDCAE", "#EBC2B2", "#6A8CD6", "#FFECD2"),            // the golden hour
            new Hour("#A292C6", "#FFAE84", "#FBB69A", "#C694BE", "#5450A4", "#F8D8CC"),            // the sun goes down
            new Hour("#5566B4", "#6E8ACC", "#2A3A76", "#34448A", "#0C143C", "#A9BCEC", 1f),        // the night
            new Hour("#A79CCE", "#FFC0A2", "#F8D2D4", "#C0BEEA", "#6A88D8", "#FFE6E0"),            // the first light
        };
    }

    /// <summary>
    /// The valley (2026-12-23): six stretches of 24 m of jungle put together in art/vrapo/valley.py, one after another in ever new order: near ones in
    /// halves (what the camera has passed costs nothing), those further on whole and plainer, where the haze takes over only what's big; hills, a volcano and clouds that never come nearer. How far one has run is told by the light, not by a
    /// message: every <see cref="HourLength"/> metres another hour, so the night is something one has to run to.
    ///
    /// All the light is in the corners' colours already. Every piece drawn costs the box's processor about 0.15 ms, so there are few: some fifteen. Dino stays at z = 0.
    /// </summary>
    public sealed class RunnerWorld : MonoBehaviour
    {
        public const float Fall = 0.0009f, Stretch = 24f, Lead = 12f, HourLength = 400f, HourBlend = 90f;
        /// <summary>How many stretches stand (the first ends behind the camera), where the plainer ones begin, where the plainest, and from where
        /// only what looks over the bend of the world; from where a thing on the path and an egg are drawn plainer, from where a thing's shade isn't, and from
        /// where what lies on the path is behind the bend of the world, eggs and all (only the gate looks over it). The export leaves out what can't be seen from there: change them in art/vrapo/valley.py (NEAR, LAST, OVER) and export.py too.</summary>
        const int Stretches = 7;
        const float Half = Stretch / 2f, NearUntil = 26f, LastFrom = 50f, OverFrom = 98f, ThingFar = 36f, ShadeUntil = 45f, EggFar = 20f, Hidden = 108f;
        const float HazeFrom = 26f, HazeTo = 130f;
        /// <summary>The way the sunlight goes (art/vrapo/bake.py SUN).</summary>
        public static readonly Vector3 SunWay = new Vector3(0.42f, -0.78f, 0.46f).normalized;

        readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();
        RunnerArt _art;
        Transform _far;
        // a stretch as it stands: its first half (or all of it), its second, its floor
        sealed class Slot { public Transform At; public MeshFilter A, B, Floor; }
        readonly Slot[] _slots = new Slot[Stretches];
        readonly List<int> _kinds = new List<int>();        // which stretch stands n-th along the course
        System.Random _rng;
        float _distance;

        // a thing on the path, as it's drawn near and further off
        sealed class Thing { public MeshFilter Shown; public MeshRenderer Drawn; public bool Tall; public Transform At; public Mesh Near, Far; public MeshRenderer Shade; }
        readonly List<Thing> _things = new List<Thing>();

        readonly Matrix4x4[] _eggs = new Matrix4x4[96], _eggsFar = new Matrix4x4[96];
        int _eggCount, _eggFarCount;

        static readonly int SkyId = Shader.PropertyToID("_VrapoSkyLight"), SunId = Shader.PropertyToID("_VrapoSunLight"), HazeId = Shader.PropertyToID("_VrapoHaze"), FarId = Shader.PropertyToID("_VrapoFar"), TintId = Shader.PropertyToID("_VrapoTint"),
            TopId = Shader.PropertyToID("_VrapoTop"), WorldId = Shader.PropertyToID("_VrapoWorld"), WayId = Shader.PropertyToID("_VrapoSun"), ShadeId = Shader.PropertyToID("_VrapoShade"), BackId = Shader.PropertyToID("_Far");

        public static RunnerWorld Create(RunnerArt art, Transform parent)
        {
            var w = new GameObject("Valley").AddComponent<RunnerWorld>();
            w.transform.SetParent(parent, false);
            w.Build(art);
            return w;
        }

        public Mesh MeshOf(string name) => _meshes.TryGetValue(name, out var m) ? m : null;

        void Build(RunnerArt art)
        {
            _art = art;
            if (art.kit != null)
                foreach (var f in art.kit.GetComponentsInChildren<MeshFilter>(true)) _meshes[f.name.Substring(2)] = f.sharedMesh;   // (v_...)
            for (int i = 0; i < Stretches; i++)
            {
                var at = new GameObject("Stretch").transform;
                at.SetParent(transform, false);
                _slots[i] = new Slot { At = at, A = Piece("Things", null, _art.place, at), B = Piece("Things", null, _art.place, at), Floor = Piece("Floor", null, _art.ground, at) };
            }
            _far = new GameObject("Far").transform;
            _far.SetParent(transform, false);
            // the volcano, mountains, hills and clouds are one piece
            var back = new Material(_art.thing) { name = "Backdrop", renderQueue = (int)RenderQueue.Geometry + 30 };
            back.SetFloat(BackId, 1f);
            Piece("Backdrop", MeshOf("Backdrop"), back, _far);
            Sky();
            Shader.SetGlobalVector(WorldId, new Vector4(Fall, HazeFrom, 1f / (HazeTo - HazeFrom), 0f));
            Shader.SetGlobalVector(WayId, -SunWay);
            Restart(1);
        }

        static MeshFilter Piece(string name, Mesh mesh, Material material, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var f = go.AddComponent<MeshFilter>();
            f.sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return f;
        }

        /// <summary>A thing for the path, drawn with the valley's material.</summary>
        public Transform Make(string name, Transform parent)
        {
            var f = Piece(name, MeshOf(name), _art.thing, parent);
            var t = f.transform;
            var far = MeshOf(name + "Far");
            var shade = MeshOf(name + "Shade");
            var under = shade != null && _art.shade != null ? Piece("Shade", shade, _art.shade, t).GetComponent<MeshRenderer>() : null;
            _things.Add(new Thing { Shown = f, Drawn = f.GetComponent<MeshRenderer>(), Tall = f.sharedMesh != null && f.sharedMesh.bounds.max.y > 2.5f, At = t, Near = f.sharedMesh, Far = far != null ? far : f.sharedMesh, Shade = under });
            return t;
        }

        void Sky()
        {
            // a dome in five rings (what's low is what one sees), and stars a little inside of it
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            float[] up = { -20f, 0f, 5f, 10f, 20f, 36f, 90f }, share = { 0f, 0f, 0.18f, 0.32f, 0.62f, 0.90f, 1f };
            const int around = 20;
            const float r = 500f;
            for (int i = 0; i < up.Length; i++)
                for (int j = 0; j <= around; j++)
                {
                    float a = Mathf.PI * 2f * j / around, e = up[i] * Mathf.Deg2Rad;
                    v.Add(new Vector3(Mathf.Cos(e) * Mathf.Sin(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Cos(a)) * r);
                    uv.Add(new Vector2(share[i], 0f));
                    if (i == 0 || j == 0) continue;
                    int o = i * (around + 1) + j, p = o - around - 1;
                    t.AddRange(new[] { p - 1, o - 1, o, p - 1, o, p });
                }
            var rng = new System.Random(11);
            for (int i = 0; i < 90; i++)
            {
                float a = (float)(rng.NextDouble() - 0.5) * 2.6f, e = Mathf.Asin(0.05f + 0.6f * (float)rng.NextDouble()), s = 0.7f + 1.3f * (float)Math.Pow(rng.NextDouble(), 3);
                var d = new Vector3(Mathf.Cos(e) * Mathf.Sin(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Cos(a));
                Vector3 x = Vector3.Cross(Vector3.up, d).normalized * s, y = Vector3.Cross(d, x);
                int o = v.Count;
                v.Add(d * r - x); v.Add(d * r + y); v.Add(d * r + x); v.Add(d * r - y);
                // (the sky's own colour where it is: by day there is nothing to see)
                float high = 0f, degrees = e * Mathf.Rad2Deg;
                for (int q = 1; q < up.Length; q++)
                    if (degrees >= up[q - 1]) high = Mathf.Lerp(share[q - 1], share[q], Mathf.InverseLerp(up[q - 1], up[q], degrees));
                for (int q = 0; q < 4; q++) uv.Add(new Vector2(high, 0.5f + 0.5f * (float)rng.NextDouble()));
                t.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 });
            }
            var m = new Mesh { name = "Vrapo sky" };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 5000f);
            m.UploadMeshData(true);
            Piece("Sky", m, _art.sky, _far);
        }

        /// <summary>A new valley for a new run.</summary>
        public void Restart(int seed)
        {
            _rng = new System.Random(seed);
            _kinds.Clear();
            Go(0f);
        }

        int Kind(int n)
        {
            while (_kinds.Count <= n)
            {
                int k;
                do k = _rng.Next(RunnerSizes.Stretches);
                while (_kinds.Count > 0 && k == _kinds[_kinds.Count - 1] || _kinds.Count > 1 && k == _kinds[_kinds.Count - 2]);
                _kinds.Add(k);
            }
            return _kinds[n];
        }

        /// <summary>The world as it stands when Dino has run this far.</summary>
        public void Go(float distance)
        {
            _distance = distance;
            Measured();
            // (the first ends 14 m behind Dino at the most: the camera is nearer to him than that)
            int first = Mathf.Max(0, Mathf.CeilToInt((distance + Lead - Stretch - 14f) / Stretch));
            for (int i = 0; i < Stretches; i++)
            {
                int n = first + i, k = Kind(n);
                float z = n * Stretch - Lead - distance;
                var slot = _slots[n % Stretches];
                slot.At.localPosition = new Vector3(0f, 0f, z);
                if (z < _near)
                {
                    Show(slot.A, NearA[k]);
                    Show(slot.B, z + Half < _near ? NearB[k] : FarB[k]);
                    Show(slot.Floor, Floor[k]);
                }
                else
                {
                    bool last = z >= _last;
                    Show(slot.A, z >= OverFrom ? Over[k] : last ? Last[k] : FarAll[k]);
                    Show(slot.B, null);
                    Show(slot.Floor, last ? null : FarFloor[k]);
                }
            }
        }

        void Show(MeshFilter f, string name)
        {
            var mesh = name != null ? MeshOf(name) : null;
            if (f.sharedMesh == mesh) return;
            f.sharedMesh = mesh;
            f.gameObject.SetActive(mesh != null);
        }

        float _near = NearUntil, _last = LastFrom, _nextLook;

        /// <summary>PerfLab: near= and last= (m) put the plainer valley elsewhere, to see on the box what the corners cost.</summary>
        void Measured()
        {
            if (Time.unscaledTime < _nextLook) return;
            _nextLook = Time.unscaledTime + 1f;
            _near = Switch("near", NearUntil);
            _last = Switch("last", LastFrom);
        }

        static float Switch(string key, float fallback) =>
            float.TryParse(PerfSwitches.Get(key), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : fallback;

        static readonly string[] NearA = Named("Stretch", "A"), NearB = Named("Stretch", "B"), Floor = Named("Floor", ""),
            FarB = Named("Stretch", "BFar"), FarAll = Named("Stretch", "Far"), FarFloor = Named("Floor", "Far"), Last = Named("Stretch", "Last"), Over = Named("Stretch", "Over");
        static string[] Named(string what, string end) { var s = new string[RunnerSizes.Stretches]; for (int i = 0; i < s.Length; i++) s[i] = $"{what}{i}{end}"; return s; }

        /// <summary>The next place along the course, from <paramref name="at"/> on, where a long-neck can stand beside the path without a tree in him: how
        /// far along, and on which side (-1 left, 1 right). Never far: there is one in every stretch.</summary>
        public (float at, int side) RoomForNeck(float at)
        {
            for (float z = at; z < at + Stretch; z += 0.5f)
            {
                int n = Mathf.FloorToInt((z + Lead) / Stretch);
                float inside = z + Lead - n * Stretch;
                foreach (var (stretch, side, from, to) in RunnerSizes.NeckRoom)
                    if (stretch == Kind(n) && inside >= from && inside <= to) return (z, side);
            }
            return (at, -1);
        }

        /// <summary>The light at this many metres into the day.</summary>
        public void Light(float metres)
        {
            float h = Mathf.Max(0f, metres) / HourLength;
            int i = Mathf.FloorToInt(h);
            float into = (h - i) * HourLength;
            // the new hour comes in over the last metres of the old one
            float t = Mathf.SmoothStep(0f, 1f, (into - (HourLength - HourBlend)) / HourBlend);
            var now = Hour.Lerp(Hour.Day[i % Hour.Day.Length], Hour.Day[(i + 1) % Hour.Day.Length], t);
            Shader.SetGlobalColor(SkyId, now.Sky);
            Shader.SetGlobalColor(SunId, now.Sun);
            Shader.SetGlobalColor(HazeId, now.Haze);
            Shader.SetGlobalColor(FarId, now.Far);
            Shader.SetGlobalColor(TintId, now.Tint);
            var top = now.Top;
            top.a = now.Night;
            Shader.SetGlobalColor(TopId, top);
            // what's left of the light where Dino's shadow falls: the sky's part of what lies in the sun
            var shade = new Color(Left(now.Sky.r, now.Sun.r), Left(now.Sky.g, now.Sun.g), Left(now.Sky.b, now.Sun.b), 1f);
            Shader.SetGlobalColor(ShadeId, shade);
        }

        static float Left(float sky, float sun) => (0.86f * sky + 0.06f * sun) / Mathf.Max(0.001f, sky + sun);

        /// <summary>One egg more in this frame's picture.</summary>
        public void Egg(in Matrix4x4 at)
        {
            if (at.m23 < EggFar) { if (_eggCount < _eggs.Length) _eggs[_eggCount++] = at; }
            else if (at.m23 < Hidden && _eggFarCount < _eggsFar.Length) _eggsFar[_eggFarCount++] = at;
        }

        public void Draw(float dt)
        {
            foreach (var t in _things)
            {
                if (!t.Shown.gameObject.activeInHierarchy) continue;
                float z = t.At.localPosition.z;
                bool seen = t.Tall || z < Hidden;
                if (t.Drawn.enabled != seen) t.Drawn.enabled = seen;
                var mesh = z > ThingFar ? t.Far : t.Near;
                if (t.Shown.sharedMesh != mesh) t.Shown.sharedMesh = mesh;
                if (t.Shade != null && t.Shade.enabled != z < ShadeUntil) t.Shade.enabled = z < ShadeUntil;
            }
            Eggs(MeshOf("Egg"), _eggs, _eggCount);
            Eggs(MeshOf("EggFar"), _eggsFar, _eggFarCount);
            _eggCount = _eggFarCount = 0;
        }

        void Eggs(Mesh egg, Matrix4x4[] at, int count)
        {
            if (count == 0 || egg == null || _art.eggs == null) return;
            var rp = new RenderParams(_art.eggs) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, worldBounds = new Bounds(Vector3.zero, Vector3.one * 400f) };
            Graphics.RenderMeshInstanced(rp, egg, 0, at, count);
        }
    }
}
