using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Space
{
    /// <summary>
    /// A planet of the galaxy as one sees it: a ball of 6 500 corners, its rim of air, its ring, what stands on it. All of it is worked out on a thread of its own; <see cref="Work"/> only hands it to
    /// the graphics chip. It sleeps, bare and moonlit, till he lands: then its colours run from there as far as he has seen it, and its trees spring up behind them. From far away one he doesn't know is a dark ball.
    /// </summary>
    public sealed class SmallWorld
    {
        const int Step = Ground.Cell, Wide = Ground.Steps / Step + 1;

        public readonly Planet Planet;
        public Ground Ground { get; private set; }
        public List<Grown> Grown { get; private set; }
        public Vector3 At => Planet.At;
        public float Radius => Planet.Radius;
        /// <summary>Its ground and what grows are worked out (the rules can begin); it can be drawn.</summary>
        public bool Made => Volatile.Read(ref _stage) == 1;
        public bool Ready => _ball != null;
        /// <summary>Its colour from far away.</summary>
        public Color Tint { get; }
        /// <summary>The colour of the light it throws back, that one sees from far away.</summary>
        public Color Glint { get; }

        readonly SpaceArt _art;
        readonly Transform _root;
        readonly List<UnityEngine.Object> _own = new List<UnityEngine.Object>();
        readonly Material _ground, _airOwn;
        PlanetBall.Corner[] _corners;
        Exception _failed;
        int _stage;
        Renderer _ball, _air;
        static readonly int WakeId = Shader.PropertyToID("_Wake"), MistId = Shader.PropertyToID("_Mist"), TintId = Shader.PropertyToID("_Tint");

        sealed class Kind { public Mesh Mesh; public Material Material; public Matrix4x4[] All; public Vector3[] Where; public float[] Wide, Far, Since; public readonly Matrix4x4[] Now = new Matrix4x4[Most]; }
        const int Most = 90;
        List<Kind> _things;
        Vector3 _wokeAt = Vector3.up;
        float _seen = -99f, _front, _mist = -1f;
        Color _airTint;

        static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
        };
        static readonly ushort[][] Faces = { PlanetBall.Triangles(Wide, 6, false), PlanetBall.Triangles(Wide, 6, true) };

        public SmallWorld(Planet planet, SpaceArt art, Material world, Transform parent)
        {
            Planet = planet;
            _art = art;
            var w = planet.World;
            var l = w.Look;
            _root = new GameObject($"Planet {planet.Id} {w.Kind}").transform;
            _root.SetParent(parent, false);
            _root.localPosition = planet.At;
            bool calm = w.Kind is PlanetKind.Gas or PlanetKind.Rainbow, soft = w.Kind is PlanetKind.Desert or PlanetKind.Ice or PlanetKind.Candy or PlanetKind.Crater;
            var ramp = Ramp(l);
            _own.Add(ramp);
            _ground = Own(world);
            _ground.SetTexture("_Ramp", ramp);
            _ground.SetTexture("_Faces", art.faces);
            _ground.SetVector("_Place", new Vector4(l.Map * 6, l.Sea, l.Latitude, 0.55f));
            _ground.SetVector("_Feel", new Vector4(calm ? 0.05f : 0.085f, calm ? 0.09f : soft ? 0.20f : 0.28f, w.Kind == PlanetKind.Toxic ? 0.45f : 1f, Mathf.Max(2f, Mathf.Round(w.Radius * (calm ? 0.09f : 0.2f)))));
            _ground.SetColor("_Own", new Color(l.Air.R, l.Air.G, l.Air.B, 1f));
            _ground.SetVector("_Middle", new Vector4(planet.At.x, planet.At.y, planet.At.z, w.Radius));
            _airOwn = Own(art.air);
            _airTint = new Color(l.Air.R, l.Air.G, l.Air.B, 0.85f);
            Glint = Color.Lerp(new Color(l.Air.R, l.Air.G, l.Air.B), Color.white, 0.35f);
            var (c, _) = l.At(l.Sea > 0f && w.Kind != PlanetKind.Ocean ? Mathf.Lerp(l.Sea, 1f, 0.3f) : 0.5f);
            Tint = new Color(c.R, c.G, c.B);
            var maps = art.Heights;
            new Thread(() => { try { Make(maps); } catch (Exception e) { _failed = e; } }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "Planet" }.Start();
        }

        Material Own(Material from) { var m = new Material(from); _own.Add(m); return m; }

        static Texture2D Ramp(PlanetLook l)
        {
            const int n = 256;
            var t = new Texture2D(n, 1, TextureFormat.RGBA32, false, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Ramp" };
            var c = new Color32[n];
            for (int i = 0; i < n; i++) { var (rgb, glow) = l.At(i / (n - 1f)); c[i] = new Color(rgb.R, rgb.G, rgb.B, glow); }
            t.SetPixels32(c);
            t.Apply(false, true);
            return t;
        }

        // ---- on its thread

        void Make(byte[] maps)
        {
            var g = new Ground(Planet.World, maps);
            var grown = Growth.On(g);
            var v = new PlanetBall.Corner[6 * Wide * Wide];
            for (int f = 0; f < 6; f++)
                for (int r = 0; r < Wide; r++)
                    for (int c = 0; c < Wide; c++)
                    {
                        int row = r * Step, column = c * Step;
                        var up = g.Mirrored(Ground.Direction(f, row, column));
                        var n = g.Normal(up);
                        // (darker under a tree)
                        float open = 1f;
                        foreach (var t in grown)
                        {
                            float wide = Growth.Wide(t.What) * t.Size * 1.5f, d = Globe.Between(up, t.Up) * Planet.Radius / Mathf.Max(wide, 1.1f);
                            if (d < 1f) open *= Mathf.Lerp(0.5f, 1f, d * d * (3f - 2f * d));
                        }
                        byte P(float q) => (byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(q, -1f, 1f) * 127f);
                        byte o = (byte)(open * 255f);
                        v[(f * Wide + r) * Wide + c] = new PlanetBall.Corner
                        {
                            At = up * (Planet.Radius + g.Corner(f, row, column)), Normal = new Color32(P(n.x), P(n.y), P(n.z), 0), Colour = new Color32(o, o, o, 255),
                            Uv = new Vector4(column / (float)Ground.Steps, 1f - row / (float)Ground.Steps, f, g.Map(up)),
                        };
                    }
            _corners = v;
            Grown = grown;
            Ground = g;
            Volatile.Write(ref _stage, 1);
        }

        /// <summary>Hands on what the thread has finished; true when something was done (one thing a frame).</summary>
        public bool Work()
        {
            if (_failed != null) { Debug.LogException(_failed); _failed = null; }
            if (!Made || Ready) return false;
            var m = new Mesh { name = "Ground" };
            m.SetVertexBufferParams(_corners.Length, Layout);
            m.SetVertexBufferData(_corners, 0, 0, _corners.Length, 0, MeshUpdateFlags.DontValidateIndices);
            m.SetIndices(Faces[Planet.World.Look.Flip ? 1 : 0], MeshTopology.Triangles, 0, false);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 2.4f * Radius);
            m.UploadMeshData(true);
            _corners = null;
            _ball = Show("Ground", m, _ground);
            _air = Show("Air", Quad(), _airOwn);
            if (Planet.World.Look.Ring)
            {
                var own = Own(_art.ring);
                var t = Planet.World.Look.RingTint;
                own.SetColor("_Tint", new Color(t.R, t.G, t.B, 1f));
                Show("Ring", Band(1.45f * Radius, 2.05f * Radius), own).transform.localRotation = Quaternion.Euler(14f + Planet.Id * 37 % 23, 0f, 9f + Planet.Id * 53 % 19);
            }
            Things();
            return true;
        }

        MeshRenderer Show(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _own.Add(mesh);
            return r;
        }

        const float Reach = 1.3f;     // (how far the air goes: Tundu/YjetAir's _Wide)

        static Mesh Quad() => new Mesh
        {
            name = "Air", vertices = new[] { new Vector3(-Reach, -Reach, 0f), new Vector3(Reach, -Reach, 0f), new Vector3(-Reach, Reach, 0f), new Vector3(Reach, Reach, 0f) },
            uv = new[] { new Vector2(-Reach, -Reach), new Vector2(Reach, -Reach), new Vector2(-Reach, Reach), new Vector2(Reach, Reach) }, triangles = new[] { 0, 2, 1, 1, 2, 3 },
        };

        static Mesh Band(float from, float to)
        {
            const int n = 72;
            var v = new Vector3[(n + 1) * 2];
            var u = new Vector2[v.Length];
            var t = new int[n * 6];
            for (int i = 0; i <= n; i++)
            {
                float a = i * 2f * Mathf.PI / n;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = d * from; v[i * 2 + 1] = d * to;
                u[i * 2] = new Vector2(0f, i); u[i * 2 + 1] = new Vector2(1f, i);
                if (i == n) break;
                int k = i * 6, q = i * 2;
                t[k] = q; t[k + 1] = q + 1; t[k + 2] = q + 2; t[k + 3] = q + 1; t[k + 4] = q + 3; t[k + 5] = q + 2;
            }
            return new Mesh { name = "Ring", vertices = v, uv = u, triangles = t };
        }

        void Things()
        {
            var by = new Dictionary<string, List<Grown>>();
            foreach (var t in Grown) { if (!by.TryGetValue(t.What, out var l)) by[t.What] = l = new List<Grown>(); l.Add(t); }
            _things = new List<Kind>();
            foreach (var kv in by)
            {
                int n = kv.Value.Count;
                var k = new Kind { Mesh = _art.Of(kv.Key), Material = _art.thing, All = new Matrix4x4[n], Where = new Vector3[n], Wide = new float[n], Far = new float[n], Since = new float[n] };
                if (k.Mesh == null) continue;
                for (int i = 0; i < n; i++)
                {
                    var t = kv.Value[i];
                    k.Where[i] = At + t.Up * (Radius + t.Altitude);
                    k.All[i] = Matrix4x4.TRS(k.Where[i], Quaternion.LookRotation(t.Ahead, t.Up), Vector3.one * t.Size);
                    k.Wide[i] = Mathf.Max(Growth.Tall(t.What), 2.2f) * t.Size;
                }
                _things.Add(k);
            }
            Spread();
        }

        void Spread()
        {
            if (_things == null) return;
            foreach (var k in _things) for (int i = 0; i < k.Far.Length; i++) k.Far[i] = Globe.Between((k.Where[i] - At).normalized, _wokeAt) * Radius;
        }

        // ---- drawn

        /// <summary>Its colours have come so far from there (m; under 0: it sleeps).</summary>
        public void Wake(Vector3 from, float metres, float dt)
        {
            if ((from - _wokeAt).sqrMagnitude > 1e-6f) { _wokeAt = from; Spread(); }
            bool whole = metres >= Mathf.PI * Radius, known = _seen < -9f && whole;
            // (the front shines while it runs, not where it waits)
            _front = Mathf.MoveTowards(_front, metres > _seen + 0.02f && _seen > -9f ? 1f : 0f, dt * 2.5f);
            _seen = metres;
            _ground.SetVector(WakeId, new Vector4(from.x, from.y, from.z, metres < 0f ? -50f : whole ? 1000f : metres));
            if (_things == null || metres < 0f) return;
            foreach (var k in _things) for (int n = 0; n < k.Since.Length; n++) if (known) k.Since[n] = 9f; else if (k.Since[n] < 9f && metres > k.Far[n]) k.Since[n] += dt;
        }

        /// <summary>The air's rim turned to a camera, before it draws.</summary>
        public void Face(Camera cam)
        {
            if (_air == null) return;
            var to = At - cam.transform.position;
            float d = Mathf.Max(to.magnitude, Radius * 1.06f);
            _air.transform.SetPositionAndRotation(At, Quaternion.LookRotation(to / d, Mathf.Abs(Vector3.Dot(to / d, cam.transform.up)) > 0.99f ? cam.transform.right : cam.transform.up));
            _air.transform.localScale = Vector3.one * (Radius / Mathf.Sqrt(1f - Radius * Radius / (d * d)));
            float mist = _seen < 0f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(60f, 230f, d - Radius)) : 0f;
            if (_mist != mist) { _mist = mist; _airOwn.SetColor(TintId, new Color(_airTint.r, _airTint.g, _airTint.b, _airTint.a * (1f - 0.94f * mist))); }
            _ground.SetVector(MistId, new Vector4(mist, _front, 0f, 0f));
        }

        /// <summary>What stands on it and is in sight; <paramref name="him"/>: nothing stands between the eye and him.</summary>
        public void Draw(Camera cam, Vector3 him, bool here)
        {
            if (_things == null || _seen < 0f) return;
            var eye = cam.transform.position;
            var from = eye - At;
            float off = from.magnitude - Radius;
            if (off > 230f) return;
            var f = cam.transform.forward;
            float t = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), wide = Mathf.Sqrt(1f + t * t * (1f + cam.aspect * cam.aspect));
            var p = new RenderParams(_art.thing) { camera = cam, layer = 0, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, lightProbeUsage = LightProbeUsage.Off, worldBounds = new Bounds(At, Vector3.one * Radius * 6f) };
            foreach (var k in _things)
            {
                int n = 0;
                for (int i = 0; i < k.All.Length && n < Most; i++)
                {
                    float r = k.Wide[i], grow = k.Since[i] > 2f ? 1f : Mathf.Max(0f, SpaceHud.Pop(k.Since[i] * 0.8f));
                    if (grow <= 0.02f) continue;
                    var to = k.Where[i] - eye;
                    float d = to.magnitude, ahead = Vector3.Dot(to, f);
                    if (ahead < -r || d > r * 75f || d > r * 2f && (ahead + r) * wide < d) continue;
                    float along = -Vector3.Dot(from, to) / Mathf.Max(0.01f, d);
                    if (along > 0f && along < d - r)
                    {
                        float least = Radius - 0.7f - r;
                        if (least > 0f && from.sqrMagnitude - along * along < least * least) continue;
                    }
                    if (here)
                    {
                        var line = him - eye;
                        float on = Mathf.Clamp01(Vector3.Dot(to, line) / line.sqrMagnitude), clear = 1f;
                        if (on > 0f && on < 0.93f) clear = ((to - line * on).magnitude - r * 0.5f) / (r * 0.55f);
                        clear = Mathf.Clamp01(Mathf.Min(clear, (d - r * 0.9f) / 1.4f));
                        if (clear <= 0.02f) continue;
                        grow *= 1f - (1f - clear) * (1f - clear);
                    }
                    ref var m = ref k.Now[n++];
                    m = k.All[i];
                    if (grow == 1f) continue;
                    m.m00 *= grow; m.m10 *= grow; m.m20 *= grow; m.m01 *= grow; m.m11 *= grow; m.m21 *= grow; m.m02 *= grow; m.m12 *= grow; m.m22 *= grow;
                }
                if (n == 0) continue;
                p.material = k.Material;
                Graphics.RenderMeshInstanced(p, k.Mesh, 0, k.Now, n);
            }
        }

        public void Show(bool on) { if (_root.gameObject.activeSelf != on) _root.gameObject.SetActive(on); }

        public void Dispose()
        {
            foreach (var o in _own) UnityEngine.Object.Destroy(o);
            if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
        }
    }
}
