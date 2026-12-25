using System.Collections.Generic;
using MoveIt.Games.Volley;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Arcade
{
    public enum RideHour { Morning, Day, Golden, Evening }

    /// <summary>
    /// The fair the ride goes through (art/ride/world.py): the camera is on rails, so each 24 m of the way has a mesh of its own with just what its cameras see; one of them is shown at a time.
    /// Round it the hills, the sea, the sky; what turns or drifts (the big wheel, the carousel, boats) is drawn by itself.
    /// </summary>
    public sealed class RideWorld
    {
        public const int WayLayer = 29, PhotoLayer = 30;

        sealed class Stretch { public string Name; public float From, To; public Renderer Things, Ground; }

        public readonly RideTrack Track;
        public readonly Transform Root;
        readonly List<Stretch> _ways = new List<Stretch>();
        Stretch _station, _photo, _shown;
        readonly Transform _dome, _rim, _carousel;
        readonly Transform[] _cabins = new Transform[12], _horses = new Transform[8], _boats = new Transform[7];
        readonly List<Mesh> _meshes = new List<Mesh>();
        readonly Vector3 _hub, _merry;
        readonly Quaternion _wheelTurn;
        readonly float _merrySize;
        float _time;
        public RideHour Now { get; private set; }
        public string Shown => _shown?.Name ?? "";
        public Vector3 Sun { get; }

        public RideWorld(RideKit kit, Transform parent)
        {
            Root = new GameObject("Fair").transform;
            Root.SetParent(parent, false);
            var b = kit.world.GetData<byte>();
            int n = RideKit.Int(b, 8), at = 28 + n * 40;
            Track = new RideTrack(b.GetSubArray(0, at).ToArray());
            Sun = RideKit.Three(b, at);
            _hub = RideKit.Three(b, at + 12) + Vector3.up * 13.3f;
            _wheelTurn = Quaternion.Euler(0f, RideKit.Float(b, at + 24), 0f);
            _merry = RideKit.Three(b, at + 28);
            _merrySize = RideKit.Float(b, at + 40);
            float x0 = RideKit.Float(b, at + 44), x1 = RideKit.Float(b, at + 48), z0 = RideKit.Float(b, at + 52), z1 = RideKit.Float(b, at + 56);
            kit.ground.SetVector("_Map", new Vector4(x0, z0, 1f / (x1 - x0), 1f / (z1 - z0)));
            int count = RideKit.Int(b, at + 60);
            at += 64;
            for (int i = 0; i < count; i++)
            {
                var s = new Stretch { Name = RideKit.Text(b, ref at) };
                s.From = RideKit.Float(b, at);
                s.To = RideKit.Float(b, at + 4);
                at += 8;
                s.Things = Read(b, ref at, s.Name, kit.place);
                s.Ground = Read(b, ref at, s.Name + " Ground", kit.ground);
                if (s.Name == "Station") _station = s;
                else if (s.Name == "Photo") { _photo = s; foreach (var r in new[] { s.Things, s.Ground }) if (r != null) r.gameObject.layer = PhotoLayer; }
                else _ways.Add(s);
            }
            // what is there all the time
            RideKit.Put("Hills", kit.MeshOf("Hills"), kit.hills, Root);
            RideKit.Put("Woods", kit.MeshOf("Woods"), kit.hills, Root);
            RideKit.Put("Peaks", kit.MeshOf("Peaks"), kit.hills, Root);
            RideKit.Put("Sea", kit.MeshOf("Sea"), kit.sea, Root);
            _dome = RideKit.Put("Sky", Dome(), kit.sky, Root).transform;
            var rnd = new System.Random(4);
            float R(float a, float c) => a + (float)rnd.NextDouble() * (c - a);
            for (int i = 0; i < 17; i++)
            {
                float a = i / 17f * 6.283f + R(-0.1f, 0.1f), far = R(430f, 640f), size = R(95f, 190f);
                var c = RideKit.Put($"Cloud{i % 4}", kit.MeshOf($"Cloud{i % 4}"), kit.clouds, Root).transform;
                c.localPosition = new Vector3(Mathf.Sin(a) * far, R(70f, 230f), 30f + Mathf.Cos(a) * far);
                c.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                c.localScale = new Vector3(size, size * R(0.7f, 0.95f), size * 0.7f);
            }
            var toy = kit.Toy(Color.white);
            _rim = kit.Put("WheelRim", toy, Root).transform;
            for (int i = 0; i < _cabins.Length; i++) _cabins[i] = kit.Put($"Cabin{i % 4}", toy, Root).transform;
            _carousel = kit.Put("CarouselTop", toy, Root).transform;
            for (int i = 0; i < _horses.Length; i++) _horses[i] = kit.Put($"Horse{i % 3}", toy, Root).transform;
            for (int i = 0; i < _boats.Length; i++)
            {
                _boats[i] = kit.Put($"Boat{i % 4}", toy, Root).transform;
                _boats[i].localScale = Vector3.one * R(0.9f, 1.5f);
                _boats[i].localPosition = new Vector3(-150f + 300f * (i + R(0.2f, 0.8f)) / _boats.Length, 0f, R(128f, 230f));
            }
            Hour(RideHour.Day);
            Step(0f, Vector3.zero);
        }

        Renderer Read(Unity.Collections.NativeArray<byte> b, ref int at, string name, Material material)
        {
            Vector3 mid = RideKit.Three(b, at), half = RideKit.Three(b, at + 12);
            int nv = RideKit.Int(b, at + 24), ni = RideKit.Int(b, at + 28);
            at += 32;
            if (nv == 0) return null;
            var m = new Mesh { name = name };
            _meshes.Add(m);
            m.SetVertexBufferParams(nv, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.SNorm16, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4));
            m.SetVertexBufferData(b.GetSubArray(at, nv * 16).Reinterpret<RideKit.Corner16>(1), 0, 0, nv, 0, RideKit.Quiet);
            at += nv * 16;
            at += RideKit.Indices(m, b, at, nv, ni);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            m.UploadMeshData(true);
            var r = RideKit.Put(name, m, material, Root);
            r.transform.localPosition = mid;
            r.transform.localScale = half;
            r.gameObject.layer = WayLayer;
            r.enabled = false;
            return r;
        }

        public void Destroy()
        {
            foreach (var m in _meshes) Object.Destroy(m);
            Object.Destroy(_dome.GetComponent<MeshFilter>().sharedMesh);
        }

        static Mesh Dome()
        {
            const int around = 28;
            float[] up = { -0.35f, -0.12f, -0.02f, 0.04f, 0.10f, 0.18f, 0.28f, 0.42f, 0.60f, 0.80f, 0.95f, 1.0f };
            var at = new List<Vector3>();
            var tri = new List<int>();
            for (int j = 0; j < up.Length; j++)
                for (int i = 0; i < around; i++)
                {
                    float a = i * Mathf.PI * 2f / around, r = Mathf.Sqrt(Mathf.Max(0f, 1f - up[j] * up[j]));
                    at.Add(new Vector3(Mathf.Cos(a) * r, up[j], Mathf.Sin(a) * r));
                }
            for (int j = 0; j < up.Length - 1; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = j * around + i, c = j * around + (i + 1) % around;
                    tri.AddRange(new[] { a, c, a + around, c, c + around, a + around });
                }
            var m = new Mesh { name = "Sky" };
            m.SetVertices(at);
            m.SetTriangles(tri, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 5000f);
            return m;
        }

        // ---- shown

        void Show(Stretch s)
        {
            if (_shown == s) return;
            void On(Stretch q, bool on) { if (q == null) return; if (q.Things != null) q.Things.enabled = on; if (q.Ground != null) q.Ground.enabled = on; }
            On(_shown, false);
            On(s, true);
            _shown = s;
        }

        /// <summary>The ride is there on its way: what its camera sees from there.</summary>
        public void At(float s)
        {
            s = Track.Wrap(s);
            foreach (var w in _ways) if (s >= w.From && s < w.To) { Show(w); return; }
            Show(_ways[0]);
        }
        public void Station() => Show(_station);
        /// <summary>What the camera in the drop sees (only it does).</summary>
        public void Photo(bool on) { if (_photo.Things != null) _photo.Things.enabled = on; if (_photo.Ground != null) _photo.Ground.enabled = on; }

        static Color Lin(float r, float g, float b) => new Color(r, g, b, 1f);
        static Color Hex(string s) => ColorUtility.TryParseHtmlString(s, out var c) ? c.linear : Color.magenta;

        /// <summary>The light of an hour: the sun is always where it was painted, its colour and the sky's change.</summary>
        public void Hour(RideHour h)
        {
            Now = h;
            var (sky, sun, lamp, haze, hazeSun, top, tint) = h switch
            {
                RideHour.Morning => (Lin(0.52f, 0.56f, 0.72f), Lin(0.88f, 0.70f, 0.50f), Lin(1.4f, 1.2f, 0.9f), Hex("#FCE9DA"), Hex("#FFE3B8"), Hex("#93C9EE"), Lin(1.00f, 0.98f, 0.95f)),
                RideHour.Golden => (Lin(0.46f, 0.45f, 0.64f), Lin(1.04f, 0.62f, 0.30f), Lin(1.6f, 1.3f, 0.9f), Hex("#F7D3B8"), Hex("#FFC98A"), Hex("#6FA0E0"), Lin(1.04f, 0.90f, 0.78f)),
                RideHour.Evening => (Lin(0.34f, 0.34f, 0.62f), Lin(0.62f, 0.32f, 0.30f), Lin(2.2f, 1.7f, 1.0f), Hex("#E9A9B4"), Hex("#FFB08A"), Hex("#4456A8"), Lin(0.80f, 0.68f, 0.84f)),
                _ => (Lin(0.56f, 0.62f, 0.72f), Lin(0.82f, 0.74f, 0.60f), Lin(1.4f, 1.2f, 0.9f), Hex("#DCF0F4"), Hex("#F7F4E4"), Hex("#7CC8F2"), Lin(1.00f, 1.00f, 1.00f)),
            };
            Shader.SetGlobalVector("_RideSkyLight", sky);
            Shader.SetGlobalVector("_RideSunLight", sun);
            Shader.SetGlobalVector("_RideLamp", lamp);
            Shader.SetGlobalVector("_RideHaze", haze);
            Shader.SetGlobalVector("_RideHazeSun", hazeSun);
            Shader.SetGlobalVector("_RideTop", top);
            Shader.SetGlobalVector("_RideSun", Sun);
            _tint = tint;
        }
        Color _tint;

        /// <summary><paramref name="dark"/>: how much the riders are in the tent's dark (0..1).</summary>
        public void Step(float dt, Vector3 eye, float dark = 0f)
        {
            _time += dt;
            Shader.SetGlobalFloat("_RideClock", _time);
            var tint = Color.Lerp(_tint, _tint * new Color(0.52f, 0.44f, 0.70f, 1f), dark);
            Shader.SetGlobalVector("_RideTint", tint);
            Shader.SetGlobalVector("_VolleyTint", tint);        // (the riders are drawn by Volejboll!'s and Vrapo!'s shaders)
            Shader.SetGlobalVector("_VrapoTint", tint);
            Shader.SetGlobalVector("_VrapoWorld", Vector4.zero);
            float turn = _time * 7f;
            _rim.SetPositionAndRotation(_hub, _wheelTurn * Quaternion.Euler(0f, 0f, turn));
            for (int i = 0; i < _cabins.Length; i++)
            {
                float a = (turn + i * 30f) * Mathf.Deg2Rad;
                _cabins[i].SetPositionAndRotation(_hub + _wheelTurn * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 10.5f, _wheelTurn * Quaternion.Euler(0f, 0f, 5f * Mathf.Sin(_time * 1.3f + i * 2f)));
            }
            float round = _time * 24f;
            _carousel.SetPositionAndRotation(_merry, Quaternion.Euler(0f, round, 0f));
            _carousel.localScale = Vector3.one * _merrySize;
            for (int i = 0; i < _horses.Length; i++)
            {
                float a = i * 45f - round, r = a * Mathf.Deg2Rad;
                _horses[i].SetPositionAndRotation(_merry + new Vector3(Mathf.Cos(r) * 3.9f, 0.10f + 0.22f * Mathf.Sin(_time * 2.4f + i * 2.4f), Mathf.Sin(r) * 3.9f) * _merrySize, Quaternion.Euler(0f, 90f - a, 0f));
                _horses[i].localScale = Vector3.one * _merrySize * 0.92f;
            }
            for (int i = 0; i < _boats.Length; i++)
            {
                var p = _boats[i].localPosition;
                p.x += dt * (0.5f + 0.14f * i) * (i % 2 == 0 ? 1f : -1f);
                if (Mathf.Abs(p.x) > 170f) p.x = -Mathf.Sign(p.x) * 168f;
                p.y = 0.10f * Mathf.Sin(_time * 1.1f + i);
                _boats[i].SetLocalPositionAndRotation(p, Quaternion.Euler(3f * Mathf.Sin(_time * 0.9f + i), i % 2 == 0 ? 0f : 180f, 4f * Mathf.Sin(_time * 0.7f + i * 2f)));
            }
        }
    }
}
