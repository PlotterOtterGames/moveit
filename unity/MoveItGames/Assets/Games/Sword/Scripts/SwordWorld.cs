using System;
using System.Collections.Generic;
using MoveIt.Games.Sports;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace MoveIt.Games.Sword
{
    /// <summary>The art (art/sword's Places.fbx and SwordKit.fbx, tools/sword's sheet) and the materials, set by the scene
    /// builder.</summary>
    [Serializable]
    public sealed class SwordArt
    {
        [Tooltip("Places.fbx: the four places' pieces (art/sword/places.py).")] public Mesh[] places;
        [Tooltip("place_seats_<place>.txt: the crowd's seats.")] public TextAsset[] seats;
        [Tooltip("SwordKit.fbx: the swords, the staff and the shields (art/sword/swords.py).")] public Mesh[] kit;
        [Tooltip("Tundu/Place: the near pieces; its _LITE, _SKY, _WATER and _PLANKS copies.")]
        public Material place, placeLite, placeSky, placeWater, placePlanks;
        [Tooltip("Tundu/ArenaGlow: halos round lanterns and torches.")] public Material halo;
        [Tooltip("Tundu/Fx additive with the soft dot: glows, flashes, trails.")] public Material glow;
        [Tooltip("Tundu/Crowd: the crowds (Sporte!'s atlas).")] public Material crowd;
        [Tooltip("Tundu/Athlete: the swords and shields, coloured by region.")] public Material athlete;
        [Tooltip("Tundu/AthleteGhost, depth and colour: the see-through hero.")] public Material ghostDepth, ghostColour;
        [Tooltip("Tundu/Athlete two-sided: capes.")] public Material cape;
        [Tooltip("Tundu/Fx with the HUD sheet (alpha): the comic bursts in the world.")] public Material burst;
        [Tooltip("tools/sword/art.py's sheet and its rectangles.")] public Texture2D sheet;
        public TextAsset sheetJson;

        /// <summary>The kit's mesh called <paramref name="name"/>.</summary>
        public Mesh KitMesh(string name)
        {
            if (kit == null || string.IsNullOrEmpty(name)) return null;
            foreach (var m in kit) if (m != null && m.name == name) return m;
            return null;
        }
    }

    /// <summary>
    /// The four duelling places of the climb (art/sword/places.py's kit, lit at the vertices by Tundu/Place): the lake's
    /// jetty in the morning, the pirates' cove at sunset, the castle's bridge at night, the ruins above the clouds. A place
    /// is its walkway (24 planks that fall away in sudden death: <see cref="StepPlanks"/>), its near and far pieces, its sky,
    /// its water (the splash's rings: <see cref="Splash"/>), its halos, its crowd (Sporte!'s <see cref="Fans"/> on the kit's
    /// seats) and its light (<see cref="SwordLooks.Theme"/>: the shader's globals, the key light, the air).
    /// </summary>
    public sealed class SwordWorld : MonoBehaviour
    {
        /// <summary>The walkway's top over the water, its ends from its middle (m: places.py's PLAT_Y and HALF).</summary>
        public const float PlatformY = 0.9f, Half = 3f;
        public const int Planks = 24;
        public const float PlankLength = 2f * Half / Planks;
        static readonly string[] Prefix = { "Lake", "Ship", "Castle", "Clouds" };

        SwordArt _art;
        Light _sun;
        Camera _cam;
        Transform _place;
        Material _crowdMaterial;
        public Fans Crowd { get; private set; }
        public int Place { get; private set; } = -1;
        /// <summary>Where people sit (camera flashes don't fit the period: they wave instead).</summary>
        public readonly List<Vector3> Seats = new List<Vector3>();

        readonly float[] _drop = new float[Planks];
        readonly float[] _fallFrom = new float[Planks];

        public void Init(SwordArt art, Light sun, Camera cam)
        {
            _art = art;
            _sun = sun;
            _cam = cam;
            // the kit's world is still: no shader global left over from another game bends it
            Shader.SetGlobalFloat("_TunduCurve", 0f);
            Shader.SetGlobalVector("_PlankInfo", new Vector4(-Half + PlankLength * 0.5f, PlankLength, PlatformY - 0.05f, Planks));
            Shader.SetGlobalVector("_PlaceSplash", new Vector4(0f, 0f, -100f, 0f));
            ResetPlanks();
        }

        /// <summary>
        /// Draws every material once, out of sight, as the scene starts (a tiny quad each, a hidden camera, a 16 px texture):
        /// the box's GPU driver compiles a shader's program the first time something is drawn with it, and on the box the
        /// first place with lamps (the glows' shader) stalled the map 1.3 s, the first hit's sparks and the see-through hero
        /// likewise (2026-11-25). Each material carries its own keywords, so exactly the variants the game uses compile.
        /// </summary>
        public static void Prewarm(IEnumerable<Material> materials)
        {
            const int layer = 30;
            var rt = RenderTexture.GetTemporary(16, 16, 16);
            var go = new GameObject("Shader prewarm") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.cullingMask = 1 << layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 5f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.targetTexture = rt;
            go.transform.position = new Vector3(0f, -500f, 0f);
            var quad = new Mesh { name = "Prewarm quad" };
            quad.vertices = new[] { new Vector3(-0.1f, -0.1f, 0f), new Vector3(0.1f, -0.1f, 0f), new Vector3(0.1f, 0.1f, 0f), new Vector3(-0.1f, 0.1f, 0f) };
            quad.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            quad.uv2 = new[] { Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
            var drawn = new List<GameObject>();
            foreach (var m in materials)
            {
                if (m == null) continue;
                var q = new GameObject("prewarm " + m.name) { layer = layer, hideFlags = HideFlags.HideAndDontSave };
                q.transform.position = go.transform.position + Vector3.forward * 1f;
                q.AddComponent<MeshFilter>().sharedMesh = quad;
                var r = q.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
                drawn.Add(q);
            }
            cam.Render();
            foreach (var q in drawn) Destroy(q);
            cam.targetTexture = null;
            Destroy(go);
            Destroy(quad);
            RenderTexture.ReleaseTemporary(rt);
        }

        /// <summary>Builds place <paramref name="place"/> (and lights it), the last one gone.</summary>
        public void Build(int place)
        {
            place = Mathf.Clamp(place, 0, Prefix.Length - 1);
            if (place == Place && _place != null) return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Place = place;
            if (_place != null) Destroy(_place.gameObject);
            Crowd = null;
            Seats.Clear();
            _place = new GameObject($"Place {place}").transform;
            _place.SetParent(transform, false);
            var theme = SwordLooks.Places[place];
            Light(theme);
            string prefix = Prefix[place];
            int vertices = 0;
            if (_art.places != null)
                foreach (var mesh in _art.places)
                {
                    if (mesh == null) continue;
                    string n = mesh.name;
                    if (!(n.StartsWith(prefix + "_", StringComparison.Ordinal) || n == "Platform_" + prefix)) continue;
                    var material = n.StartsWith("Platform_", StringComparison.Ordinal) ? _art.placePlanks
                        : n.EndsWith("_Sky", StringComparison.Ordinal) ? _art.placeSky
                        : n.EndsWith("_Water", StringComparison.Ordinal) ? _art.placeWater
                        : n.EndsWith("_Far", StringComparison.Ordinal) || n.EndsWith("_Sea", StringComparison.Ordinal) ? _art.placeLite
                        : n.EndsWith("_Glow", StringComparison.Ordinal) ? _art.halo
                        : _art.place;
                    var r = Show(n, _place, mesh, material);
                    // the dome follows the camera in its shader, the planks fall in theirs: never culled away
                    if (n.EndsWith("_Sky", StringComparison.Ordinal)) r.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
                    if (n.StartsWith("Platform_", StringComparison.Ordinal)) r.bounds = new Bounds(new Vector3(0f, -4f, 0f), new Vector3(8f, 24f, 10f));
                    vertices += mesh.vertexCount;
                }
            var seats = SeatsOf(place);
            if (seats != null && _art.crowd != null)
            {
                if (_crowdMaterial == null) _crowdMaterial = new Material(_art.crowd) { name = "Crowd (place)" };
                // the place's own people (art/sword/crowd.py: the chibis in the place's clothes, the console polish of
                // 2026-11-25; Sporte!'s athletes in T-shirts until then)
                var people = Resources.Load<Texture2D>($"sword_crowd_{prefix.ToLowerInvariant()}");
                if (people != null) _crowdMaterial.SetTexture("_BaseMap", people);
                _crowdMaterial.SetColor("_Tint", theme.CrowdTint);
                _crowdMaterial.SetColor("_ShadeColor", theme.CrowdTint * 0.72f);
                Crowd = Fans.Build(_place, seats.text, _crowdMaterial, 11 + place, theme.Crowd);
                foreach (var s in Venue.ParseSeats(seats.text)) Seats.Add(new Vector3(s.x, s.y + 0.9f, s.z));
            }
            ResetPlanks();
            Debug.Log($"[Sword] Place {place} ({prefix}): {vertices} vertices, {(Crowd != null ? Crowd.People : 0)} people, built in {watch.ElapsedMilliseconds} ms");
        }

        TextAsset SeatsOf(int place)
        {
            if (_art.seats == null) return null;
            string want = $"place_seats_{Prefix[place].ToLowerInvariant()}";
            foreach (var t in _art.seats) if (t != null && t.name == want) return t;
            return null;
        }

        static MeshRenderer Show(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        /// <summary>The place's light: Tundu/Place's globals, the key light, the ambient the fighters take, the camera's
        /// background.</summary>
        void Light(SwordLooks.Theme t)
        {
            static Vector4 L(Color c, float a = 1f)
            {
                var l = c.linear;
                return new Vector4(l.r, l.g, l.b, a);
            }
            Shader.SetGlobalVector("_PlaceShade", L(t.Shade));
            Shader.SetGlobalVector("_PlaceSky", L(t.Sky));
            Shader.SetGlobalVector("_PlaceBounce", L(t.Bounce));
            Shader.SetGlobalVector("_PlaceRim", L(t.Rim, t.RimStrength));
            Shader.SetGlobalVector("_PlaceRimShade", L(t.RimShade));
            Shader.SetGlobalVector("_PlaceHaze", L(t.Haze));
            Shader.SetGlobalVector("_PlaceHazeFar", L(t.HazeFar));
            Shader.SetGlobalVector("_PlaceFog", t.Fog);
            Shader.SetGlobalFloat("_PlaceNight", t.Night);
            Shader.SetGlobalVector("_PlaceWater", t.Water);
            Shader.SetGlobalVector("_PlaceFoam", L(t.Foam));
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = t.Haze;
            RenderSettings.fogStartDistance = t.Fog.x;
            RenderSettings.fogEndDistance = t.Fog.y * 1.6f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = t.Ambient;
            if (_sun != null)
            {
                _sun.color = t.Sun;
                _sun.intensity = t.SunIntensity;
                _sun.transform.rotation = Quaternion.Euler(t.SunPitch, t.SunYaw, 0f);
                _sun.shadows = LightShadows.None;
            }
            if (_cam != null)
            {
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = t.Background;
            }
        }

        // ------------------------------------------------------------------ the walkway in sudden death

        /// <summary>Every plank back in its place (a new round, a new duel).</summary>
        public void ResetPlanks()
        {
            for (int i = 0; i < Planks; i++)
            {
                _drop[i] = 0f;
                _fallFrom[i] = -1f;
            }
            Shader.SetGlobalFloatArray("_PlankDrop", _drop);
        }

        /// <summary>The planks past the platform's ends (<paramref name="edgeHero"/>, <paramref name="edgeFoe"/>, along the
        /// duel, m) shake a moment, then drop into the water, tipping.</summary>
        public void StepPlanks(float edgeHero, float edgeFoe, float time)
        {
            bool any = false;
            for (int i = 0; i < Planks; i++)
            {
                float z = -Half + PlankLength * (i + 0.5f);
                bool gone = z < edgeHero - 0.02f || z > edgeFoe + 0.02f;
                if (gone && _fallFrom[i] < 0f) _fallFrom[i] = time;
                if (_fallFrom[i] < 0f) continue;
                float t = time - _fallFrom[i];
                const float shake = 0.45f;
                _drop[i] = t < shake ? 0.025f * Mathf.Abs(Mathf.Sin(t * 70f + i)) : 0.5f * 9.81f * (t - shake) * (t - shake) + 0.02f;
                if (_drop[i] > 30f) _drop[i] = 30f;
                any = true;
            }
            if (any) Shader.SetGlobalFloatArray("_PlankDrop", _drop);
        }

        /// <summary>A fighter fell in at (x, z): rings on the water (Tundu/Place _WATER draws them).</summary>
        public void Splash(Vector3 at, float strength = 1f) =>
            Shader.SetGlobalVector("_PlaceSplash", new Vector4(at.x, at.z, Time.timeSinceLevelLoad, strength));

        /// <summary>The crowd roars (a ring-out, the super, the win).</summary>
        public void CheerCrowd(float amount = 1f) => Crowd?.Cheer(amount);

        public Vector3? RandomSeat(Random rng) => Seats.Count == 0 ? (Vector3?)null : Seats[rng.Next(Seats.Count)];

        void OnDestroy()
        {
            if (_crowdMaterial != null) Destroy(_crowdMaterial);
            Shader.SetGlobalFloatArray("_PlankDrop", new float[Planks]);
        }
    }
}
