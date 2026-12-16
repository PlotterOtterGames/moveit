using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// Shpata!'s effects (the overhaul of 2026-11-24; Superboks!'s machinery): particles (stars where a cut lands, sparks
    /// where steel meets steel, the splash's drops, confetti, each place's air: pollen over the lake, sea spray in the cove,
    /// embers from the castle's torches, sparkles above the clouds), glows facing the camera, the swords' trails (a ribbon
    /// behind the blade while it cuts) and comic bursts from tools/sword's sheet ("KLANG!", "SPLASH!"...). Two meshes drawn
    /// a frame (the glows and trails, the bursts) and a handful of particle systems.
    /// </summary>
    public sealed class SwordFx : MonoBehaviour
    {
        ParticleSystem _stars, _sparks, _confetti, _weather, _rings, _drops;
        Mesh _glowMesh, _burstMesh;
        readonly List<Vector3> _v = new List<Vector3>(), _bv = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>(), _buv = new List<Vector2>();
        readonly List<Color> _c = new List<Color>(), _bc = new List<Color>();
        readonly List<int> _t = new List<int>(), _bt = new List<int>();
        Camera _cam;
        Dictionary<string, Rect> _sheet = new Dictionary<string, Rect>();
        Dictionary<string, float> _aspect = new Dictionary<string, float>();

        sealed class Burst
        {
            public Vector3 At;
            public Rect Uv;
            public float Size, Age, Life, Turn, Aspect;
            public Color Colour = Color.white;
            /// <summary>A shockwave: grows from small to its size as it fades (else it pops in and holds).</summary>
            public bool Grow;
        }

        readonly List<Burst> _bursts = new List<Burst>();

        // a sword's trail: the last moments of its tip and its middle
        sealed class Trail
        {
            public readonly List<(Vector3 tip, Vector3 mid, float age)> Points = new List<(Vector3, Vector3, float)>();
            public Color Colour;
        }

        readonly Dictionary<int, Trail> _trails = new Dictionary<int, Trail>();
        const float TrailLife = 0.16f;

        public static SwordFx Create(Material spark, Material dot, Material glow, Material burst, TextAsset sheetJson, Camera cam)
        {
            var go = new GameObject("Sword fx");
            var fx = go.AddComponent<SwordFx>();
            fx._cam = cam;
            fx._stars = fx.Particles("Hit stars", spark, 160, 0f, 4f);
            fx._sparks = fx.Particles("Sparks", dot, 240, 6f, 1.5f);
            fx._confetti = fx.Particles("Confetti", spark, 300, 2.2f, 1.2f);
            fx._weather = fx.Particles("Air", dot, 300, 0f, 0.2f);
            fx._rings = fx.Particles("Rings", dot, 24, 0f, 0f);
            fx._drops = fx.Particles("Drops", dot, 260, 9.81f, 0.2f);
            fx._glowMesh = fx.MeshOf("Glows", glow);
            fx._burstMesh = fx.MeshOf("Bursts", burst);
            fx._sheet = Sheet(sheetJson, fx._aspect);
            return fx;
        }

        Mesh MeshOf(string name, Material material)
        {
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return mesh;
        }

        ParticleSystem Particles(string name, Material material, int max, float gravity, float drag)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity / 9.81f;
            main.startLifetime = 0.5f;
            main.startSpeed = 0f;
            main.startSize = 0.2f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            if (drag > 0f)
            {
                var limit = ps.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.drag = drag;
                limit.limit = 1000f;
            }
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.35f));
            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static void Emit(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life, Color colour)
        {
            var p = new ParticleSystem.EmitParams
            {
                position = at, velocity = velocity, startSize = size, startLifetime = life, startColor = colour,
                rotation = Random.Range(0f, 360f),
            };
            ps.Emit(p, 1);
        }

        // ------------------------------------------------------------------ what happens

        /// <summary>A cut landed: stars, a few sparks, and (a big one) a comic burst over it. <paramref name="word"/> picks the
        /// burst ("" = none).</summary>
        public void Hit(Vector3 at, bool big, Color colour, string word = "", float size = 1f)
        {
            int n = big ? 16 : 9;
            for (int i = 0; i < n; i++)
            {
                var d = Random.onUnitSphere;
                Emit(_stars, at, d * Random.Range(1.5f, big ? 4.5f : 3f), Random.Range(0.08f, big ? 0.24f : 0.16f), Random.Range(0.3f, 0.6f),
                     Color.Lerp(colour, Color.white, Random.value * 0.5f));
            }
            Emit(_rings, at, Vector3.zero, big ? 1.1f : 0.7f, 0.22f, new Color(1f, 1f, 1f, 0.8f));
            if (!string.IsNullOrEmpty(word)) Pop(at, word, (big ? 0.62f : 0.5f) * size);
        }

        /// <summary>Steel on steel (a block, two blades meeting): a shower of sparks, a flash, "KLANG!".</summary>
        public void Clang(Vector3 at, bool burst = true)
        {
            for (int i = 0; i < 22; i++)
            {
                var d = (Random.onUnitSphere + Vector3.up * 0.4f).normalized;
                Emit(_sparks, at, d * Random.Range(2.5f, 6f), Random.Range(0.03f, 0.07f), Random.Range(0.2f, 0.45f),
                     Color.Lerp(new Color(1f, 0.85f, 0.4f), Color.white, Random.value * 0.6f));
            }
            Emit(_rings, at, Vector3.zero, 0.8f, 0.16f, new Color(1f, 0.95f, 0.8f, 0.9f));
            if (burst) Pop(at, "klang", 0.5f, 0.5f);
        }

        /// <summary>A cut into a shield: blue-white sparks and a ring.</summary>
        public void Block(Vector3 at)
        {
            for (int i = 0; i < 10; i++)
                Emit(_sparks, at, Random.onUnitSphere * Random.Range(1f, 3f), Random.Range(0.04f, 0.07f), Random.Range(0.15f, 0.3f), new Color(0.7f, 0.9f, 1f));
            Emit(_rings, at, Vector3.zero, 0.6f, 0.18f, new Color(0.6f, 0.85f, 1f, 0.7f));
        }

        /// <summary>A dodge: a whoosh of air where the cut went by.</summary>
        public void Whoosh(Vector3 at)
        {
            for (int i = 0; i < 6; i++)
                Emit(_sparks, at + Random.insideUnitSphere * 0.15f, Random.onUnitSphere * 0.8f, Random.Range(0.08f, 0.14f), 0.3f, new Color(1f, 1f, 1f, 0.5f));
            Emit(_rings, at, Vector3.zero, 0.9f, 0.25f, new Color(0.75f, 1f, 0.8f, 0.6f));
        }

        /// <summary>A fighter hits the water (or the clouds): a crown of drops (puffs), "SPLASH!". Showdown's smaller ones
        /// (an enemy leaping up out of it, one knocked back in): <paramref name="size"/> under 1, no word.</summary>
        public void Splash(Vector3 at, bool clouds, float size = 1f, bool word = true)
        {
            var water = clouds ? new Color(1f, 0.92f, 0.98f, 0.85f) : new Color(0.82f, 0.95f, 1f, 0.95f);
            int count = Mathf.RoundToInt(70 * size);
            float lift = 0.55f + 0.45f * size;
            for (int i = 0; i < count; i++)
            {
                var d = Random.insideUnitCircle;
                var v = new Vector3(d.x * 2.2f, Random.Range(3.5f, 7.5f) * lift, d.y * 2.2f);
                Emit(clouds ? _weather : _drops, at + new Vector3(d.x * 0.4f, 0.05f, d.y * 0.4f), clouds ? v * 0.35f : v,
                     Random.Range(clouds ? 0.3f : 0.07f, clouds ? 0.7f : 0.16f), Random.Range(0.7f, 1.3f), water);
            }
            Emit(_rings, at + Vector3.up * 0.05f, Vector3.zero, 2.2f * Mathf.Max(0.5f, size), 0.4f, new Color(1f, 1f, 1f, 0.6f));
            if (word) Pop(at + Vector3.up * 1.4f, "splash", 1.1f, 1.1f);
        }

        public void Confetti(Vector3 at, int count = 140)
        {
            Color[] colours = { new Color(1f, 0.79f, 0.24f), new Color(1f, 0.35f, 0.31f), new Color(0.19f, 0.78f, 0.96f), new Color(0.48f, 0.38f, 1f), Color.white };
            for (int i = 0; i < count; i++)
                Emit(_confetti, at + new Vector3(Random.Range(-2.5f, 2.5f), Random.Range(0f, 1f), Random.Range(-1f, 2f)),
                     new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(2.5f, 5.5f), Random.Range(-1f, 1f)), Random.Range(0.08f, 0.16f),
                     Random.Range(1.6f, 2.6f), colours[Random.Range(0, colours.Length)]);
        }

        /// <summary>The place's air this frame: pollen in the lake's sun, spray and flecks in the cove, embers rising from the
        /// castle's torches, sparkles above the clouds.</summary>
        public void Air(int place, float dt)
        {
            float rate = place switch { 0 => 7f, 1 => 10f, 2 => 12f, 3 => 14f, _ => 0f };
            int n = Mathf.FloorToInt(rate * dt + Random.value);
            for (int i = 0; i < n; i++)
            {
                switch (place)
                {
                    case 0:
                        Emit(_weather, new Vector3(Random.Range(-6f, 6f), Random.Range(1f, 4.5f), Random.Range(-3f, 8f)), new Vector3(0.15f, 0.05f, 0f),
                             Random.Range(0.02f, 0.045f), 5f, new Color(1f, 0.96f, 0.8f, 0.55f));
                        break;
                    case 1:
                        Emit(_weather, new Vector3(Random.Range(-7f, 7f), Random.Range(0.1f, 1.2f), Random.Range(-3f, 10f)), new Vector3(0.6f, 0.4f, 0f),
                             Random.Range(0.03f, 0.06f), 1.6f, new Color(1f, 0.9f, 0.85f, 0.5f));
                        break;
                    case 2:
                    {
                        // from a torch on the bridge's parapets, drifting up
                        float x = Random.value < 0.5f ? -1.37f : 1.37f;
                        float z = new[] { -2.4f, 0f, 2.4f }[Random.Range(0, 3)];
                        Emit(_weather, new Vector3(x, SwordWorld.PlatformY + 1.35f, z), new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.6f, 1.1f), Random.Range(-0.1f, 0.1f)),
                             Random.Range(0.02f, 0.04f), Random.Range(1.2f, 2f), new Color(1f, 0.6f, 0.2f, 0.9f));
                        break;
                    }
                    default:
                        Emit(_weather, new Vector3(Random.Range(-8f, 8f), Random.Range(-1f, 5f), Random.Range(-2f, 12f)), Vector3.up * 0.2f,
                             Random.Range(0.04f, 0.08f), 2.5f, new Color(1f, 0.85f, 1f, 0.7f));
                        break;
                }
            }
        }

        // ------------------------------------------------------------------ the swords' trails

        /// <summary>Fighter <paramref name="id"/>'s sword this frame: its tip and middle while it <paramref name="cutting"/>;
        /// the trail drawn behind it fades in <see cref="TrailLife"/>.</summary>
        public void SwordTrail(int id, Vector3 tip, Vector3 mid, bool cutting, Color colour, float dt)
        {
            if (!_trails.TryGetValue(id, out var trail)) _trails[id] = trail = new Trail();
            for (int i = trail.Points.Count - 1; i >= 0; i--)
            {
                var p = trail.Points[i];
                p.age += dt;
                if (p.age > TrailLife) trail.Points.RemoveAt(i);
                else trail.Points[i] = p;
            }
            if (cutting) trail.Points.Add((tip, mid, 0f));
            trail.Colour = colour;
        }

        void DrawTrails()
        {
            foreach (var trail in _trails.Values)
            {
                var pts = trail.Points;
                for (int i = 1; i < pts.Count; i++)
                {
                    var (t0, m0, a0) = pts[i - 1];
                    var (t1, m1, a1) = pts[i];
                    float f0 = 1f - a0 / TrailLife, f1 = 1f - a1 / TrailLife;
                    int b = _v.Count;
                    _v.Add(m0); _v.Add(t0); _v.Add(t1); _v.Add(m1);
                    _uv.Add(new Vector2(0.5f, 0.15f)); _uv.Add(new Vector2(0.5f, 0.5f)); _uv.Add(new Vector2(0.5f, 0.5f)); _uv.Add(new Vector2(0.5f, 0.15f));
                    var c0 = trail.Colour;
                    var c1 = trail.Colour;
                    c0.a *= f0 * f0;
                    c1.a *= f1 * f1;
                    _c.Add(c0); _c.Add(c0); _c.Add(c1); _c.Add(c1);
                    _t.Add(b); _t.Add(b + 1); _t.Add(b + 2); _t.Add(b); _t.Add(b + 2); _t.Add(b + 3);
                    // and its back (a ribbon seen from either side)
                    _t.Add(b); _t.Add(b + 2); _t.Add(b + 1); _t.Add(b); _t.Add(b + 3); _t.Add(b + 2);
                }
            }
        }

        // ------------------------------------------------------------------ drawn each frame

        public void BeginFrame()
        {
            _v.Clear();
            _uv.Clear();
            _c.Clear();
            _t.Clear();
        }

        public void EndFrame(float dt)
        {
            DrawTrails();
            _glowMesh.Clear();
            if (_v.Count > 0)
            {
                _glowMesh.SetVertices(_v);
                _glowMesh.SetUVs(0, _uv);
                _glowMesh.SetColors(_c);
                _glowMesh.SetTriangles(_t, 0, true);
                _glowMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 400f);
            }
            DrawBursts();
        }

        /// <summary>A comic burst <paramref name="name"/> (tools/sword's sheet) popping in at <paramref name="at"/>,
        /// <paramref name="size"/> metres high.</summary>
        public void Pop(Vector3 at, string name, float size, float life = 0.62f)
        {
            if (!_sheet.TryGetValue(name, out var uv)) return;
            _bursts.Add(new Burst { At = at, Uv = uv, Size = size, Life = life, Turn = Random.Range(-12f, 12f), Aspect = _aspect.TryGetValue(name, out var a) ? a : 1f });
        }

        /// <summary>A ring of air blasting out from a big blow (the sheet's ring, facing the camera, growing as it
        /// fades: the console polish of 2026-11-25).</summary>
        public void Shockwave(Vector3 at, Color colour, float size = 1.9f)
        {
            if (!_sheet.TryGetValue("ring", out var uv)) return;
            _bursts.Add(new Burst { At = at, Uv = uv, Size = size, Life = 0.32f, Turn = 0f, Aspect = 1f, Grow = true,
                                    Colour = Color.Lerp(colour, Color.white, 0.45f) });
        }

        /// <summary>The comic bursts gone at once (the camera cut to another shot).</summary>
        public void ClearBursts() => _bursts.Clear();

        void DrawBursts()
        {
            _bv.Clear();
            _buv.Clear();
            _bc.Clear();
            _bt.Clear();
            var right = _cam != null ? _cam.transform.right : Vector3.right;
            var up = _cam != null ? _cam.transform.up : Vector3.up;
            var toward = _cam != null ? -_cam.transform.forward : Vector3.back;
            for (int i = _bursts.Count - 1; i >= 0; i--)
            {
                var b = _bursts[i];
                b.Age += Time.unscaledDeltaTime;
                if (b.Age > b.Life) { _bursts.RemoveAt(i); continue; }
                float u = b.Age / b.Life;
                float scale = b.Age < 0.08f ? Mathf.Lerp(0.2f, 1.18f, b.Age / 0.08f) : b.Age < 0.16f ? Mathf.Lerp(1.18f, 1f, (b.Age - 0.08f) / 0.08f) : 1f - 0.12f * Mathf.Clamp01((u - 0.7f) / 0.3f);
                float alpha = 1f - Mathf.Clamp01((u - 0.72f) / 0.28f);
                if (b.Grow)
                {
                    scale = 0.18f + 0.82f * (1f - (1f - u) * (1f - u));
                    alpha = Mathf.Pow(1f - u, 1.4f);
                }
                float h = b.Size * scale * 0.5f, w = h * b.Aspect;
                var rot = Quaternion.AngleAxis(b.Turn, toward);
                var r = rot * right * w;
                var uvec = rot * up * h;
                var at = b.At + toward * 0.25f + up * (0.05f * u);
                int k = _bv.Count;
                _bv.Add(at - r - uvec);
                _bv.Add(at - r + uvec);
                _bv.Add(at + r + uvec);
                _bv.Add(at + r - uvec);
                _buv.Add(new Vector2(b.Uv.xMin, b.Uv.yMin));
                _buv.Add(new Vector2(b.Uv.xMin, b.Uv.yMax));
                _buv.Add(new Vector2(b.Uv.xMax, b.Uv.yMax));
                _buv.Add(new Vector2(b.Uv.xMax, b.Uv.yMin));
                var c = b.Colour;
                c.a *= alpha;
                for (int q = 0; q < 4; q++) _bc.Add(c);
                _bt.Add(k); _bt.Add(k + 1); _bt.Add(k + 2); _bt.Add(k); _bt.Add(k + 2); _bt.Add(k + 3);
            }
            _burstMesh.Clear();
            if (_bv.Count == 0) return;
            _burstMesh.SetVertices(_bv);
            _burstMesh.SetUVs(0, _buv);
            _burstMesh.SetColors(_bc);
            _burstMesh.SetTriangles(_bt, 0, true);
            _burstMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 400f);
        }

        /// <summary>A glow facing the camera this frame.</summary>
        public void Glow(Vector3 at, float size, Color colour)
        {
            var right = _cam != null ? _cam.transform.right : Vector3.right;
            var up = _cam != null ? _cam.transform.up : Vector3.up;
            int b = _v.Count;
            var r = right * size * 0.5f;
            var u = up * size * 0.5f;
            _v.Add(at - r - u);
            _v.Add(at - r + u);
            _v.Add(at + r + u);
            _v.Add(at + r - u);
            _uv.Add(new Vector2(0f, 0f));
            _uv.Add(new Vector2(0f, 1f));
            _uv.Add(new Vector2(1f, 1f));
            _uv.Add(new Vector2(1f, 0f));
            for (int k = 0; k < 4; k++) _c.Add(colour);
            _t.Add(b); _t.Add(b + 1); _t.Add(b + 2); _t.Add(b); _t.Add(b + 2); _t.Add(b + 3);
        }

        /// <summary>Stars circling a dizzy head.</summary>
        public void DizzyStars(Vector3 head, float time)
        {
            for (int i = 0; i < 5; i++)
            {
                float a = time * 3.2f + i * Mathf.PI * 2f / 5f;
                Glow(head + new Vector3(Mathf.Cos(a) * 0.42f, 0.34f + Mathf.Sin(a * 2f) * 0.04f, Mathf.Sin(a) * 0.3f), 0.22f, new Color(1f, 0.9f, 0.3f, 0.95f));
            }
        }

        /// <summary>A line of glow from a to b (lightning in zigzags).</summary>
        public void Bolt(Vector3 a, Vector3 b, float width, Color colour, int zig = 6, float jitter = 0.18f)
        {
            var prev = a;
            var dir = b - a;
            var side = _cam != null ? Vector3.Cross(dir.normalized, _cam.transform.forward).normalized : Vector3.up;
            for (int i = 1; i <= zig; i++)
            {
                var next = Vector3.Lerp(a, b, i / (float)zig) + (i < zig ? side * Random.Range(-jitter, jitter) : Vector3.zero);
                var seg = next - prev;
                var w = Vector3.Cross(seg.normalized, _cam != null ? _cam.transform.forward : Vector3.forward).normalized * width;
                int bi = _v.Count;
                _v.Add(prev - w); _v.Add(prev + w); _v.Add(next + w); _v.Add(next - w);
                _uv.Add(new Vector2(0.5f, 0f)); _uv.Add(new Vector2(0.5f, 1f)); _uv.Add(new Vector2(0.5f, 1f)); _uv.Add(new Vector2(0.5f, 0f));
                for (int k = 0; k < 4; k++) _c.Add(colour);
                _t.Add(bi); _t.Add(bi + 1); _t.Add(bi + 2); _t.Add(bi); _t.Add(bi + 2); _t.Add(bi + 3);
                prev = next;
            }
        }

        // ------------------------------------------------------------------ the sheet

        [Serializable]
        sealed class SheetJson
        {
            public int[] size;
            public SpriteJson[] sprites;
        }

        [Serializable]
        sealed class SpriteJson
        {
            public string name;
            public int[] rect;
        }

        /// <summary>tools/sword's sheet by name: uv rectangles (0..1, y up), and (into <paramref name="aspects"/>) each
        /// picture's width over its height.</summary>
        public static Dictionary<string, Rect> Sheet(TextAsset json, Dictionary<string, float> aspects = null)
        {
            var map = new Dictionary<string, Rect>();
            if (json == null) return map;
            var data = JsonUtility.FromJson<SheetJson>(json.text);
            if (data?.sprites == null || data.size == null || data.size.Length < 2) return map;
            float w = data.size[0], h = data.size[1];
            foreach (var s in data.sprites)
            {
                if (s.rect == null || s.rect.Length < 4) continue;
                float x = (s.rect[0] + 0.5f) / w, top = s.rect[1] + 0.5f, width = (s.rect[2] - 1f) / w, height = s.rect[3] - 1f;
                map[s.name] = new Rect(x, 1f - (top + height) / h, width, height / h);
                if (aspects != null) aspects[s.name] = s.rect[2] / Mathf.Max(1f, s.rect[3]);
            }
            return map;
        }
    }
}
