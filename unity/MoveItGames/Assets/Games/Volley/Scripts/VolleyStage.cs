using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Volley
{
    public enum VolleyHour { Morning, Day, Golden, Sunset }

    /// <summary>
    /// The beach Volejboll! is played on (art/volley/beach.py): the sand with the court, the sea and its bay, everything that stands about, the people on their towels,
    /// the umpire on their chair, the net. The light of the hour is a handful of colours every shader reads (Shaders/VolleyCommon.hlsl): nothing here is lit by a lamp.
    /// </summary>
    public sealed class VolleyStage
    {
        /// <summary>The rules' court is 8 x 16 m; drawn it is this much smaller (heights as they are), so that the people on it are big.</summary>
        public const float Wide = 0.86f, Long = 0.74f;
        /// <summary>A place of the rules as drawn.</summary>
        public static Vector3 At(Vector3 p) => new Vector3(p.x * Wide, p.y, p.z * Long);
        public static Vector3 At(Vector2 p, float y = 0f) => new Vector3(p.x * Wide, y, p.y * Long);
        /// <summary>Toward the sun (art/vrapo/bake.py SUN).</summary>
        public static readonly Vector3 Sun = new Vector3(-0.42f, 0.78f, -0.46f).normalized;
        /// <summary>Half the net's width; its lower and upper edge.</summary>
        public const float NetHalf = 4f * Wide + 0.36f, NetLow = 0.80f, NetHigh = VolleyMatch.NetHeight;

        struct Light { public Color Sky, Sun, Haze, Far, Top, Sea, Tint; }
        static Color C(string s) => ColorUtility.TryParseHtmlString(s, out var c) ? c : Color.magenta;
        static readonly Light[] Hours =
        {
            new Light { Sky = C("#B9C2E4"), Sun = C("#FFD9B4"), Haze = C("#F4E9E4"), Far = C("#DCE6EE"), Top = C("#6FB2EA"), Sea = C("#F2F2F6"), Tint = C("#FFF6EE") },
            new Light { Sky = C("#B3C3E6"), Sun = C("#FFDDA6"), Haze = C("#E9F1F2"), Far = C("#C9E4F2"), Top = C("#4FA9EC"), Sea = C("#FFFFFF"), Tint = C("#FFFFFF") },
            new Light { Sky = C("#B9B4DA"), Sun = C("#FFD08E"), Haze = C("#FFF0D6"), Far = C("#FFEBCB"), Top = C("#58AAEE"), Sea = C("#FBEEDF"), Tint = C("#FFF3E0") },
            new Light { Sky = C("#B2A2D4"), Sun = C("#FFB684"), Haze = C("#FFD8BA"), Far = C("#FFCFA4"), Top = C("#8A8CE0"), Sea = C("#F2D2D2"), Tint = C("#FFE9DC") },
        };
        static readonly int SkyId = Shader.PropertyToID("_VolleySkyLight"), SunId = Shader.PropertyToID("_VolleySunLight"), HazeId = Shader.PropertyToID("_VolleyHaze"), FarId = Shader.PropertyToID("_VolleyFar"),
            TopId = Shader.PropertyToID("_VolleyTop"), SeaId = Shader.PropertyToID("_VolleySeaLight"), TintId = Shader.PropertyToID("_VolleyTint"), WayId = Shader.PropertyToID("_VolleySun"),
            BallId = Shader.PropertyToID("_VolleyBall"), NetId = Shader.PropertyToID("_VolleyNet"), ClockId = Shader.PropertyToID("_VolleyClock");

        readonly Transform _root, _boats, _buoys;
        readonly VolleyFigure _umpire;
        readonly List<Mesh> _own = new List<Mesh>();
        float _clock, _cheer, _cheerFor, _netAge = 99f, _netHard, _pointFor = -1f, _pointed;
        Vector2 _netAt;
        Vector3 _watched;
        int _pointsTo;

        /// <summary>The umpire's seat (beach.py's chair).</summary>
        static readonly Vector3 Seat = new Vector3(4.60f, 1.46f, 0f);

        public VolleyStage(VolleyKit kit, Transform parent)
        {
            _root = new GameObject("Beach").transform;
            _root.SetParent(parent, false);
            foreach (string n in new[] { "Things0", "Things1", "Things2", "Things3", "Things4", "Things5", "Things6", "Things7", "Inland", "Lines" }) kit.Put(kit.beach, "Beach " + n, _root, kit.place);
            kit.Put(kit.beach, "Beach Sand", _root, kit.sand);
            kit.Put(kit.beach, "Beach Sea", _root, kit.sea);
            kit.Put(kit.beach, "Beach Bay", _root, kit.far);
            kit.Put(kit.beach, "Beach Clouds", _root, kit.far);
            kit.Put(kit.beach, "Beach Crowd", _root, kit.watchers);
            _boats = kit.Put(kit.beach, "Beach Boats", _root, kit.place);
            _buoys = kit.Put(kit.beach, "Beach Buoys", _root, kit.place);
            Own("Sky", Dome(), kit.sky);
            Own("Net", Net(), kit.net);
            _umpire = new VolleyFigure(kit, VolleyLooks.Umpire, _root) { Low = true };
            Shader.SetGlobalVector(WayId, Sun);
            Shader.SetGlobalVector(NetId, new Vector4(0f, 0f, 0f, 99f));
            Hour(VolleyHour.Day);
        }

        public void Destroy()
        {
            _umpire.Destroy();
            foreach (var m in _own) Object.Destroy(m);
            if (_root != null) Object.Destroy(_root.gameObject);
        }

        void Own(string name, Mesh mesh, Material material)
        {
            _own.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            VolleyKit.Plain(r);
        }

        public void Hour(VolleyHour hour)
        {
            var h = Hours[(int)hour];
            Shader.SetGlobalVector(SkyId, h.Sky.linear);
            Shader.SetGlobalVector(SunId, h.Sun.linear);
            Shader.SetGlobalVector(HazeId, h.Haze.linear);
            Shader.SetGlobalVector(FarId, h.Far.linear);
            Shader.SetGlobalVector(TopId, h.Top.linear);
            Shader.SetGlobalVector(SeaId, h.Sea.linear);
            Shader.SetGlobalVector(TintId, h.Tint.linear);
        }

        // ---- what happens

        /// <summary>The people along the court throw their arms up (0..1), for that long.</summary>
        public void Cheer(float much, float seconds) { if (much >= _cheer * 0.7f) { _cheer = Mathf.Max(_cheer, much); _cheerFor = Mathf.Max(_cheerFor, seconds); } }

        /// <summary>The ball goes into the net there.</summary>
        public void HitNet(Vector3 at, float hard) { _netAt = new Vector2(at.x, at.y); _netHard = hard; _netAge = 0f; }

        /// <summary>The umpire points at the side that has the point.</summary>
        public void Point(int team) { _pointsTo = team; _pointFor = 0f; }

        public void Step(float dt, Vector3 ball)
        {
            _clock += dt;
            _netAge += dt;
            _cheerFor -= dt;
            if (_cheerFor < 0f) _cheer = Mathf.MoveTowards(_cheer, 0f, dt * 1.6f);
            _watched = Vector3.Lerp(_watched, ball, 1f - Mathf.Exp(-9f * dt));
            Shader.SetGlobalFloat(ClockId, _clock);
            Shader.SetGlobalVector(BallId, new Vector4(_watched.x, _watched.y, _watched.z, _cheer));
            Shader.SetGlobalVector(NetId, new Vector4(_netAt.x, _netAt.y, _netHard, _netAge));
            _boats.localPosition = new Vector3(2.5f * Mathf.Sin(_clock * 0.05f), 0.10f * Mathf.Sin(_clock * 0.8f), 0f);
            _buoys.localPosition = new Vector3(0f, 0.035f * Mathf.Sin(_clock * 1.3f), 0f);
            Umpire(dt);
        }

        /// <summary>On the chair, looking after the ball; after a point an arm goes out to the side that has it.</summary>
        void Umpire(float dt)
        {
            if (_pointFor >= 0f && (_pointFor += dt) > 1.7f) _pointFor = -1f;
            float up = _pointFor < 0f ? 0f : Mathf.SmoothStep(0f, 1f, (_pointFor - 0.25f) / 0.2f) * Mathf.SmoothStep(0f, 1f, (1.7f - _pointFor) / 0.25f);
            _pointed = Mathf.MoveTowards(_pointed, up, dt * 7f);
            var p = PlayerPose.Standing(new Vector3(Seat.x, Seat.y - VolleyFigure.HipsUp + 0.03f, Seat.z), -90f);
            p.Air = true;
            p.FootL = new Vector3(-0.02f, -0.27f, 0.27f);
            p.FootR = new Vector3(0.02f, -0.27f, 0.27f);
            // (facing the net along -x: team 0 is on their left)
            var to = _watched - (Seat + Vector3.up * 0.7f);
            float side = Mathf.Atan2(-to.z, -to.x) * Mathf.Rad2Deg;
            p.Head = new Vector3(Mathf.Clamp(-to.y * 14f + 6f, -25f, 28f), Mathf.Clamp(-side, -62f, 62f), 0f);
            p.HandL = new Vector3(-0.13f, 0.62f, 0.22f);
            p.HandR = new Vector3(0.13f, 0.62f, 0.22f);
            p.PalmL = p.PalmR = Vector3.down;
            p.FingerL = p.FingerR = Vector3.forward;
            if (_pointed > 0f)
            {
                bool left = _pointsTo == 0;
                float s = left ? -1f : 1f;
                var hand = Vector3.Slerp(left ? p.HandL : p.HandR, new Vector3(s * 0.55f, 1.00f, 0.10f), _pointed);
                if (left) { p.HandL = hand; p.FingerL = Vector3.Slerp(Vector3.forward, Vector3.left, _pointed); }
                else { p.HandR = hand; p.FingerR = Vector3.Slerp(Vector3.forward, Vector3.right, _pointed); }
                p.Torso = new Vector3(0f, s * 6f * _pointed, s * 5f * _pointed);
            }
            _umpire.Set(p, dt);
            _umpire.Feel(Look.Look);
        }

        // ---- made here

        Mesh Dome()
        {
            const int n = 36, m = 9;
            var at = new Vector3[(n + 1) * m];
            var tri = new int[n * (m - 1) * 6];
            float[] up = { -10f, 0f, 4f, 9f, 16f, 26f, 40f, 60f, 90f };
            for (int i = 0; i < m; i++)
                for (int j = 0; j <= n; j++)
                {
                    float a = 2f * Mathf.PI * j / n, e = up[i] * Mathf.Deg2Rad;
                    at[i * (n + 1) + j] = new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e)) * 50f;
                }
            int k = 0;
            for (int i = 0; i < m - 1; i++)
                for (int j = 0; j < n; j++)
                {
                    int p = i * (n + 1) + j;
                    tri[k++] = p; tri[k++] = p + n + 1; tri[k++] = p + 1;
                    tri[k++] = p + 1; tri[k++] = p + n + 1; tri[k++] = p + n + 2;
                }
            return new Mesh { name = "Sky", vertices = at, triangles = tri, bounds = new Bounds(Vector3.zero, Vector3.one * 100000f) };
        }

        /// <summary>The cords (uv: 10 cm a cell), the tape along the top and the bottom and down the sides, the two striped rods over the side lines (uv.x &lt; 0: solid).</summary>
        static Mesh Net()
        {
            var at = new List<Vector3>();
            var uv = new List<Vector2>();
            var colour = new List<Color>();
            var tri = new List<int>();
            const int n = 36, m = 5;
            for (int i = 0; i <= m; i++)
                for (int j = 0; j <= n; j++)
                {
                    float x = Mathf.Lerp(-NetHalf, NetHalf, (float)j / n), y = Mathf.Lerp(NetLow, NetHigh - 0.03f, (float)i / m);
                    at.Add(new Vector3(x, y, 0f)); uv.Add(new Vector2((x + NetHalf + 1f) / 0.1f, (y + 1f) / 0.1f)); colour.Add(new Color(0.94f, 0.96f, 0.98f, 1f));
                    if (i < m && j < n) { int p = i * (n + 1) + j; tri.AddRange(new[] { p, p + n + 1, p + 1, p + 1, p + n + 1, p + n + 2 }); }
                }
            void Strip(float y0, float y1, float z, Color c)
            {
                int from = at.Count;
                for (int j = 0; j <= n; j++)
                {
                    float x = Mathf.Lerp(-NetHalf, NetHalf, (float)j / n);
                    foreach (float y in new[] { y0, y1 }) { at.Add(new Vector3(x, y, z)); uv.Add(new Vector2(-1f, 0f)); colour.Add(c); }
                    if (j < n) { int p = from + 2 * j; tri.AddRange(new[] { p, p + 1, p + 2, p + 2, p + 1, p + 3 }); }
                }
            }
            var tape = new Color(1f, 0.995f, 0.97f, 1f);
            Strip(NetLow - 0.025f, NetLow + 0.03f, 0f, tape);
            Strip(NetHigh - 0.075f, NetHigh, 0.012f, tape);
            Strip(NetHigh - 0.075f, NetHigh, -0.012f, tape);
            void Box(float x, float y0, float y1, float w, Color c)
            {
                int p = at.Count;
                foreach (var q in new[] { new Vector3(x - w, y0, 0f), new Vector3(x + w, y0, 0f), new Vector3(x - w, y1, 0f), new Vector3(x + w, y1, 0f) }) { at.Add(q); uv.Add(new Vector2(-1f, 0f)); colour.Add(c); }
                tri.AddRange(new[] { p, p + 2, p + 1, p + 1, p + 2, p + 3 });
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Box(s * (NetHalf - 0.02f), NetLow, NetHigh, 0.022f, tape);
                for (int k = 0; k < 8; k++) Box(s * (4f * Wide + 0.03f), NetLow + 0.16f * k, NetLow + 0.16f * (k + 1), 0.014f, k % 2 == 0 ? new Color(0.95f, 0.33f, 0.28f) : tape);
            }
            var mesh = new Mesh { name = "Net" };
            mesh.SetVertices(at); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.SetColors(colour.ConvertAll(q => new Color(Mathf.Sqrt(q.linear.r), Mathf.Sqrt(q.linear.g), Mathf.Sqrt(q.linear.b), q.a)));
            mesh.bounds = new Bounds(new Vector3(0f, 1.2f, 0f), new Vector3(10f, 3f, 2f));
            return mesh;
        }
    }
}
