using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoveIt.Games.Arcade
{
    /// <summary>Lunapark!'s art (art/arcade: Lunapark.fbx and LunaparkItems.fbx; tools/arcade's HUD sheet and wall board)
    /// and the materials, set by the scene builder.</summary>
    [Serializable]
    public sealed class ArcadeKit
    {
        [Tooltip("Lunapark.fbx: the fair (art/arcade/fair.py).")] public Mesh[] fair;
        [Tooltip("LunaparkItems.fbx: the machines and the games' things (art/arcade/items.py).")] public Mesh[] items;
        [Tooltip("Tundu/Fair, its _LITE and _SKY copies.")] public Material fairMat, fairLite, fairSky;
        [Tooltip("Tundu/WallPanel: Muri!'s moving wall.")] public Material wallPanel;
        [Tooltip("tools/arcade's wall board picture.")] public Texture2D wallBoard;
        [Tooltip("Tundu/Fx additive: sparks (the star) and soft dots.")] public Material spark, dot;
        [Tooltip("Tundu/Fx alpha: confetti, juice, puffs.")] public Material confetti, puff;
        [Tooltip("Tundu/Fx additive, the soft dot: trails (the blades, the ball on fire).")] public Material trail;
        [Tooltip("tools/arcade/hud_art.py's sheet and its rectangles.")] public Texture2D uiSheet;
        public TextAsset uiJson;
    }

    /// <summary>
    /// The fair at the blue hour (art/arcade's kit, lit at the vertices by Tundu/Fair): six stalls in a row and the prize
    /// counter, the midway, the ferris wheel (its rim turning, the cabins hanging upright), the carousel turning, the big
    /// top, the hills and the town. It lights the scene (the shader's globals, the warm key light, the ambient the chibis
    /// take), makes the games' things from the kit (<see cref="Make"/>), runs each stall's marquee chase
    /// (<see cref="SetChase"/>) and puts the plush toys won on the prize counter's shelves.
    /// </summary>
    public sealed class ArcadeWorld : MonoBehaviour
    {
        // where things are (art/arcade/fair.py: keep the two in step)
        public static readonly float[] BoothX = { -15f, -9f, -3f, 3f, 9f, 15f, 21f };
        public const int PrizeBooth = 6;
        public const float DeckH = 0.2f, BackZ = 2.8f, MarqueeY = 3.98f, MarqueeZ = 0.02f;
        public static readonly Vector3 WheelHub = new Vector3(-7.5f, 11.2f, 26f);
        public const float WheelRadius = 9f;
        public const int WheelCabins = 12;
        public static readonly Vector3 CarouselAt = new Vector3(9.5f, 0f, 14f);
        public static readonly Vector2 Pool = new Vector2(-2.7f, -0.25f);
        public const float MuriTrackEnd = 16f;
        /// <summary>The prize counter's eight spots (fair.prize_spots), in the order the plush are won.</summary>
        public static readonly Vector3[] PrizeSpots =
        {
            new Vector3(21f - 1.5f, 1.15f, BackZ - 0.35f), new Vector3(21f - 0.5f, 1.15f, BackZ - 0.35f),
            new Vector3(21f + 0.5f, 1.15f, BackZ - 0.35f), new Vector3(21f + 1.5f, 1.15f, BackZ - 0.35f),
            new Vector3(21f - 1.0f, 1.85f, BackZ - 0.35f), new Vector3(21f, 1.85f, BackZ - 0.35f),
            new Vector3(21f + 1.0f, 1.85f, BackZ - 0.35f), new Vector3(21f, 2.55f, BackZ - 0.35f),
        };
        static readonly string[] BoothMeshes = { "Booth_Godit", "Booth_Fruta", "Booth_Muri", "Booth_Kap", "Booth_Zogu", "Booth_Koshi", "Booth_Prizes" };

        ArcadeKit _kit;
        readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();
        readonly MeshRenderer[] _booths = new MeshRenderer[7];
        Transform _wheel, _carousel;
        readonly Transform[] _cabins = new Transform[WheelCabins];
        readonly Transform[] _plush = new Transform[ArcadeProgress.Prizes];
        readonly List<Transform>[] _stallProps = new List<Transform>[7];
        MaterialPropertyBlock _block;
        float _wheelAngle, _carouselAngle;
        public ArcadeKit Kit => _kit;
        public Transform Things { get; private set; }

        public void Init(ArcadeKit kit, Light sun, Camera cam)
        {
            _kit = kit;
            _block = new MaterialPropertyBlock();
            foreach (var m in kit.fair ?? Array.Empty<Mesh>())
                if (m != null) _meshes[m.name] = m;
            foreach (var m in kit.items ?? Array.Empty<Mesh>())
                if (m != null) _meshes[m.name] = m;
            Shader.SetGlobalFloat("_TunduCurve", 0f);
            Light(sun, cam);
            var set = new GameObject("Fair").transform;
            set.SetParent(transform, false);
            int vertices = 0;
            foreach (var m in kit.fair ?? Array.Empty<Mesh>())
            {
                if (m == null) continue;
                string n = m.name;
                if (n == "Wheel_Rim" || n == "Wheel_Cabin" || n == "Carousel_Ride") continue;
                var material = n == "Fair_Sky" ? kit.fairSky : n == "Fair_Far" ? kit.fairLite : kit.fairMat;
                var r = Show(n, set, m, material);
                if (n == "Fair_Sky") r.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
                int b = Array.IndexOf(BoothMeshes, n);
                if (b >= 0) _booths[b] = r;
                vertices += m.vertexCount;
            }
            _wheel = Make("Wheel_Rim", set, WheelHub, Quaternion.identity);
            for (int i = 0; i < WheelCabins; i++) _cabins[i] = Make("Wheel_Cabin", set, WheelHub, Quaternion.identity);
            _carousel = Make("Carousel_Ride", set, CarouselAt, Quaternion.identity);
            Things = new GameObject("Things").transform;
            Things.SetParent(transform, false);
            for (int i = 0; i < _booths.Length; i++) SetChase(i, 0f);
            // the machines standing in their stalls in the hall (a round puts up its own and hides these)
            for (int i = 0; i < _stallProps.Length; i++) _stallProps[i] = new List<Transform>();
            _stallProps[0].Add(Make("Godit_Cabinet", set, BoothCentre(0) + new Vector3(0f, 0f, -0.3f), Quaternion.identity));
            for (int s = -1; s <= 1; s += 2)
            {
                var at = BoothCentre(5) + new Vector3(s * 0.82f, DeckH, 0.05f);
                _stallProps[5].Add(Make("Koshi_Machine", set, at, Quaternion.identity));
                _stallProps[5].Add(Make("Koshi_Hoop", set, at + new Vector3(0f, 1.95f, 2.28f), Quaternion.identity));
            }
            Debug.Log($"[Arcade] The fair: {vertices} vertices, {_meshes.Count} pieces");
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

        public Mesh Mesh(string name) => _meshes.TryGetValue(name, out var m) ? m : null;

        /// <summary>One of the kit's pieces as a new object (null if the kit lacks it: logged once).</summary>
        public Transform Make(string mesh, Transform parent, Vector3 position, Quaternion rotation, float scale = 1f)
        {
            var m = Mesh(mesh);
            if (m == null)
            {
                if (_missing.Add(mesh)) Debug.LogWarning($"[Arcade] {mesh} is missing from the kit: run art/arcade/build.py");
                var empty = new GameObject(mesh).transform;
                empty.SetParent(parent != null ? parent : Things, false);
                empty.SetPositionAndRotation(position, rotation);
                return empty;
            }
            var r = Show(mesh, parent != null ? parent : Things, m, _kit.fairMat);
            r.transform.SetPositionAndRotation(position, rotation);
            r.transform.localScale = Vector3.one * scale;
            return r.transform;
        }

        readonly HashSet<string> _missing = new HashSet<string>();

        /// <summary>A stall's marquee: its bulbs chasing <paramref name="rate"/> steps a second (0 = all lit).</summary>
        public void SetChase(int booth, float rate, float dim = 0.3f)
        {
            var r = booth >= 0 && booth < _booths.Length ? _booths[booth] : null;
            if (r == null) return;
            r.GetPropertyBlock(_block);
            _block.SetFloat("_ChaseRate", rate);
            _block.SetFloat("_ChaseDim", dim);
            r.SetPropertyBlock(_block);
        }

        /// <summary>A thing's colour multiplied by <paramref name="tint"/> and flashed toward <paramref name="flash"/>
        /// (its alpha = how much).</summary>
        public void Paint(Renderer r, Color tint, Color flash)
        {
            if (r == null) return;
            r.GetPropertyBlock(_block);
            _block.SetColor("_Tint", tint);
            _block.SetColor("_Flash", flash);
            r.SetPropertyBlock(_block);
        }

        /// <summary>The plush won so far on the prize counter's shelves; the others wait there dark (to be won).</summary>
        public void ShowPrizes(ArcadeProgress progress)
        {
            for (int i = 0; i < _plush.Length; i++)
            {
                if (_plush[i] == null)
                    _plush[i] = Make($"Plush_{i}", Things, PrizeSpots[i], Quaternion.identity, 1.35f);
                bool won = progress != null && progress.Tickets >= ArcadeProgress.PrizeAt[i];
                Paint(_plush[i].GetComponent<Renderer>(), won ? Color.white : new Color(0.16f, 0.14f, 0.3f), new Color(0f, 0f, 0f, 0f));
            }
        }

        /// <summary>A stall's machines as they stand in the hall: shown, or hidden while its round puts up its own.</summary>
        public void ShowStall(int booth, bool on)
        {
            if (booth < 0 || booth >= _stallProps.Length || _stallProps[booth] == null) return;
            foreach (var t in _stallProps[booth])
                if (t != null && t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
        }

        public Transform PrizeOf(int i) => i >= 0 && i < _plush.Length ? _plush[i] : null;

        public static Vector3 BoothCentre(int booth) => new Vector3(BoothX[Mathf.Clamp(booth, 0, BoothX.Length - 1)], 0f, 0f);
        public static Vector3 MarqueeOf(int booth) => BoothCentre(booth) + new Vector3(0f, MarqueeY, MarqueeZ - 0.1f);

        void Update()
        {
            float dt = Time.deltaTime;
            _wheelAngle += dt * 4.5f;
            _carouselAngle += dt * 14f;
            if (_wheel != null) _wheel.localRotation = Quaternion.Euler(0f, 0f, _wheelAngle);
            for (int i = 0; i < WheelCabins; i++)
            {
                if (_cabins[i] == null) continue;
                float a = (_wheelAngle + 360f * i / WheelCabins) * Mathf.Deg2Rad;
                // each cabin hangs from its axle, upright, swaying a little
                _cabins[i].localPosition = WheelHub + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * WheelRadius;
                _cabins[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.3f + i) * 3f);
            }
            if (_carousel != null) _carousel.localRotation = Quaternion.Euler(0f, _carouselAngle, 0f);
        }

        // ---------------------------------------------------------------- the light

        /// <summary>The blue hour: the fair's warm light from the front, the shade a deep violet, the sky's blue from above,
        /// the midway's lamplight bouncing up warm, a pink rim; the haze lilac toward the hills.</summary>
        static void Light(Light sun, Camera cam)
        {
            static Vector4 L(Color c, float a = 1f)
            {
                var l = c.linear;
                return new Vector4(l.r, l.g, l.b, a);
            }
            Shader.SetGlobalVector("_FairShade", L(Hex("#4E428F")));
            Shader.SetGlobalVector("_FairSky", L(Hex("#5E64B8")));
            Shader.SetGlobalVector("_FairBounce", L(Hex("#9A6A78")));
            Shader.SetGlobalVector("_FairRim", L(Hex("#FF9AD6"), 0.5f));
            Shader.SetGlobalVector("_FairRimShade", L(Hex("#7A72E8")));
            Shader.SetGlobalVector("_FairHaze", L(Hex("#3C3878")));
            Shader.SetGlobalVector("_FairHazeFar", L(Hex("#7A5A9A")));
            Shader.SetGlobalVector("_FairFog", new Vector4(30f, 160f, 0.6f, 0.02f));
            Shader.SetGlobalFloat("_FairNight", 1f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.4f, 0.62f);
            if (sun != null)
            {
                sun.color = Hex("#FFE4C8");
                sun.intensity = 1.05f;
                sun.transform.rotation = Quaternion.Euler(38f, 28f, 0f);
                sun.shadows = LightShadows.None;
            }
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Hex("#141938");
            }
        }

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }
}
