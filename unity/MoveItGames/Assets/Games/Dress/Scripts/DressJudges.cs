using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MoveIt.Games.Dress
{
    /// <summary>
    /// The fashion show's three judges in 3D, sitting behind their desk (the desk, the paddles and the words are the HUD's):
    /// Mimi the cat and Lumi the bunny as Tundu's chibis, Dino from Vrapo! with its own clips. Like a TV talent show's
    /// panel (Strictly's paddles): each in turn thinks, raises a paddle with their stars, and reacts (a cheer for four or
    /// five, a clap for three, a kind nod for two).
    ///
    /// They live in a little world of their own (metres): their plane z = 0, a 24 degree lens 7 m in front of it a little
    /// above them, a warm key light from the front (the chibis and the dino are the scene's only lit things). Each is
    /// placed where the HUD wants them: at a screen point (above its plaque on the desk) unprojected onto their plane.
    ///
    /// Drawn by the mirror's own camera (2026-12-03): while they show, DressGame's camera takes their lens (perspective,
    /// <see cref="Fov"/>), placed so the clothes' plane shows exactly as through the orthographic camera (<see cref="Frame"/>;
    /// DressGame draws the picture behind it that much bigger, so the stage and the doll look as before, the sparkles a
    /// unit in front 0.04 % bigger), and their little world (they, their light, their lens's place) is turned, scaled
    /// 100x and put in front of it with their lens on the camera: the very picture of them their own camera gave, in the
    /// same light (more precisely even: 60 km out, where their own camera stood, a float is ~4 mm, near a pixel of theirs). They draw after everything else (<see cref="Queue"/>: the picture, the clothes and the sparkles draw with
    /// ZTest Always or no depth). Before, they had a camera of their own, an overlay in URP's stack far from the
    /// HUD-pixel world: on the box that second camera was ~40 % of the main thread (its culling, its render graph) and the
    /// stack needed an intermediate picture copied to the screen. PerfLab judgescam=overlay (or <see cref="OldWay"/>) draws
    /// them that way, to compare.
    /// </summary>
    public sealed class DressJudges : System.IDisposable
    {
        /// <summary>HUD px between the judges (the desk's plaques), and how far up the screen their waists are.</summary>
        public const float Spacing = 414f, WaistY = 905f;
        /// <summary>Their lens: its field of view (vertical, degrees), how far in front of their plane, its clip planes (m).</summary>
        const float Fov = 24f, Depth = 7f, NearClip = 0.5f, FarClip = 30f;
        /// <summary>World units a metre of theirs when the mirror's camera draws them (a centimetre each): their near plane
        /// 50 units from the lens, they ~700, the picture's plane ~2540.</summary>
        const float Scale = 100f;
        /// <summary>After the picture (2990), the clothes (3000) and the sparkles (3100, 3110).</summary>
        const int Queue = 3200;
        static readonly Vector3 Far = new Vector3(60000f, 0f, 0f);
        /// <summary>Their lens in their little world: a little above them, looking a little down.</summary>
        static readonly Vector3 LensAt = new Vector3(0f, 1.05f, -Depth);
        static readonly Quaternion LensTurn = Quaternion.LookRotation(new Vector3(0f, -0.06f, 1f));
        static readonly int CurveId = Shader.PropertyToID("_Curve");

        /// <summary>Draws them with their own overlay camera in URP's stack, as before 2026-11-28 (to compare: PerfLab
        /// judgescam=overlay does the same on the box; DressGameTests in the editor).</summary>
        public static bool OldWay;

        readonly Camera _main, _cam;
        readonly Transform _root;
        readonly Light _light;
        readonly Chibi[] _chibi = new Chibi[2];
        /// <summary>Each judge's holder: placed and turned by the panel (a model's own root keeps its import turn).</summary>
        readonly Transform[] _body = new Transform[3];
        readonly Animator _dinoAnim;
        readonly float _dinoHeight = 1.4f;
        readonly Transform _dinoHand;       // the hand on the paddle's side
        readonly float[] _scoreAt = { -1f, -1f, -1f }, _thinkAt = { -1f, -1f, -1f };
        readonly int[] _stars = new int[3];
        /// <summary>Every renderer of theirs, and their materials: their own (what the old way draws) and copies drawn last.</summary>
        readonly List<Renderer> _renderers = new List<Renderer>();
        readonly List<Material> _materials = new List<Material>();
        readonly Dictionary<Material, Material> _queued = new Dictionary<Material, Material>(), _ownOf = new Dictionary<Material, Material>();
        bool _shown, _overlay, _hidden;
        float _guiWidth = 1920f;
        string _dinoPlaying;

        public bool Shown => _shown;
        public bool HasJudges => _chibi[0] != null || _chibi[1] != null || _body[2] != null;
        /// <summary>Whether the mirror's camera draws them now: it is to look through their lens (<see cref="Frame"/>).</summary>
        public bool DrawnByMain => _shown && !_overlay;

        static bool WantOldWay => OldWay || PerfSwitches.Get("judgescam") == "overlay";

        public DressJudges(Camera main, Transform parent, GameObject dinoPrefab, RuntimeAnimatorController dinoController, Material dinoMaterial)
        {
            _main = main;
            _root = new GameObject("Judges").transform;
            _root.SetParent(parent, false);
            _root.position = Far;
            // their own camera, for the old way only: an overlay drawn over the mirror's (URP's camera stack, depth
            // cleared, no post), far from the HUD-pixel world so neither camera draws the other's things
            var camGo = new GameObject("Judges camera");
            camGo.transform.SetParent(_root, false);
            _cam = camGo.AddComponent<Camera>();
            _cam.fieldOfView = Fov;
            _cam.nearClipPlane = NearClip;
            _cam.farClipPlane = FarClip;
            _cam.clearFlags = CameraClearFlags.Depth;
            var data = _cam.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Overlay;
            data.renderPostProcessing = false;
            data.renderShadows = false;
            // no post-processing reads the volumes: URP needn't blend them for this camera every frame (BoxGraphics does the
            // same for the scene's own cameras; this one is made later)
            _cam.SetVolumeFrameworkUpdateMode(VolumeFrameworkUpdateMode.ViaScripting);
            _cam.transform.localPosition = LensAt;
            _cam.transform.localRotation = LensTurn;
            _cam.enabled = false;

            var lightGo = new GameObject("Judges light");
            lightGo.transform.SetParent(_root, false);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Directional;
            _light.intensity = 1.05f;
            _light.color = new Color(1f, 0.94f, 0.9f);
            _light.shadows = LightShadows.None;
            lightGo.transform.localRotation = Quaternion.Euler(32f, 22f, 0f);   // turned with their world
            _light.enabled = false;

            if (Chibi.Ready)
            {
                for (int j = 0; j < 2; j++)
                {
                    _body[j] = new GameObject(j == 0 ? "Mimi" : "Lumi").transform;
                    _body[j].SetParent(_root, false);
                    _chibi[j] = Chibi.Create("Chibi", j == 0 ? MimiLook() : LumiLook(), _body[j]);
                    _chibi[j].SetFace(Chibi.Face.Smile);
                    _chibi[j].VertexLit = true;   // lit per vertex: the box's GPU pays a chibi's pixels (Superboks!'s hero too)
                    // the low-detail model (as Tenis!'s far players): a judge is ~300 px tall, and the full one's vertices
                    // were 3.3 ms of the judges' frame at the hot box's 200 MHz (2026-11-24)
                    _chibi[j].Low = true;
                }
            }
            if (dinoPrefab != null)
            {
                _body[2] = new GameObject("Dino").transform;
                _body[2].SetParent(_root, false);
                var dino = Object.Instantiate(dinoPrefab, _body[2]);
                dino.name = "Model";
                dino.transform.localRotation = Quaternion.identity;   // it faces the holder's way (as Gara! turns it)
                foreach (var r in dino.GetComponentsInChildren<Renderer>(true))
                {
                    if (dinoMaterial != null) r.sharedMaterial = dinoMaterial;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                _dinoAnim = dino.GetComponentInChildren<Animator>();
                if (_dinoAnim != null && dinoController != null) _dinoAnim.runtimeAnimatorController = dinoController;
                // its height as built (the judges are sized alike on the screen)
                var b = new Bounds(dino.transform.position, Vector3.zero);
                foreach (var r in dino.GetComponentsInChildren<Renderer>(true)) b.Encapsulate(r.bounds);
                if (b.size.y > 0.1f) _dinoHeight = b.size.y;
                foreach (var bone in dino.GetComponentsInChildren<Transform>(true))
                    if (bone.name.StartsWith("Hand") && _body[2].InverseTransformPoint(bone.position).x > 0f) _dinoHand = bone;
            }
            foreach (var body in _body)
                if (body != null) _renderers.AddRange(body.GetComponentsInChildren<Renderer>(true));
            SetVisible(false);
        }

        /// <summary>Mimi: a pink-haired cat girl, cat ears and tail, heart glasses, a lilac polo (the theme judge).</summary>
        static ChibiLook MimiLook() => new ChibiLook { Name = "Mimi", Hair = "Long", Ears = "CatEars", Top = "Polo", Bottom = "Skirt",
                                                        Shoes = null, Accessory = "HeartGlasses" }     // (the desk hides the rest)
            .Paint("hair", "#FF9AC8").Paint("hair_accent", "#FFFFFF").Paint("ears", "#FFB8D8").Paint("ears_inner", "#FF6FAE")
            .Paint("top", "#B08CFF").Paint("top_accent", "#FFFFFF").Paint("top_trim", "#7B4DDB").Paint("bottom", "#7B4DDB")
            .Paint("bottom_accent", "#B08CFF").Paint("acc", "#FF3D8B").Paint("acc_accent", "#FFFFFF").Paint("back", "#FFB8D8")
            .Paint("back_accent", "#FF6FAE");

        /// <summary>Lumi: a silver-haired bunny girl, round glasses, a sky-blue polo (the colours judge).</summary>
        static ChibiLook LumiLook() => new ChibiLook { Name = "Lumi", Hair = "Buns", Ears = "BunnyEars", Top = "Polo", Bottom = "Skirt",
                                                        Shoes = null, Accessory = "RoundGlasses" }
            .Paint("hair", "#ECE6FF").Paint("hair_accent", "#FF7EC8").Paint("ears", "#FFFFFF").Paint("ears_inner", "#FFC2E2")
            .Paint("top", "#6EC3FF").Paint("top_accent", "#FFFFFF").Paint("top_trim", "#3A6BFF").Paint("bottom", "#3A6BFF")
            .Paint("bottom_accent", "#6EC3FF").Paint("acc", "#7B4DDB").Paint("acc_accent", "#FFFFFF").Paint("back", "#FFFFFF")
            .Paint("back_accent", "#F4F0FF");

        void SetVisible(bool on)
        {
            foreach (var b in _body)
                if (b != null) b.gameObject.SetActive(on);
            _light.enabled = on;
            bool stacked = on && _overlay;
            _cam.enabled = stacked;
            var data = _main != null ? _main.GetUniversalAdditionalCameraData() : null;
            if (data == null) return;
            if (stacked && !data.cameraStack.Contains(_cam)) data.cameraStack.Add(_cam);
            if (!stacked) data.cameraStack.Remove(_cam);
        }

        /// <summary>The old way or the new: where their world is, which materials they draw with, which camera draws them.</summary>
        void ApplyWay()
        {
            if (_overlay)
            {
                _root.SetPositionAndRotation(Far, Quaternion.identity);
                _root.localScale = Vector3.one;
            }
            // (drawn by the mirror's camera, their world is put round its lens by Frame)
            foreach (var r in _renderers) Requeue(r, !_overlay);
            SetVisible(_shown && !_hidden);
        }

        /// <summary>A renderer's materials: copies drawn after everything else (<paramref name="last"/>), or their own.</summary>
        void Requeue(Renderer r, bool last)
        {
            if (r == null) return;
            r.GetSharedMaterials(_materials);
            bool changed = false;
            for (int i = 0; i < _materials.Count; i++)
            {
                var m = _materials[i];
                var want = last ? Queued(m) : m != null && _ownOf.TryGetValue(m, out var own) ? own : m;
                if (want == m) continue;
                _materials[i] = want;
                changed = true;
            }
            if (changed) r.SetSharedMaterials(_materials);
        }

        /// <summary>A copy of <paramref name="m"/> drawn after everything else (and Dino's without Vrapo!'s curve: scaled
        /// 100x, a curve left set would bend him out of the picture).</summary>
        Material Queued(Material m)
        {
            if (m == null || _ownOf.ContainsKey(m)) return m;
            if (!_queued.TryGetValue(m, out var q))
            {
                q = new Material(m) { name = m.name + " (judges)", renderQueue = Queue };
                if (q.HasProperty(CurveId)) q.SetFloat(CurveId, 0f);
                _queued[m] = q;
                _ownOf[q] = m;
            }
            return q;
        }

        /// <summary>
        /// Points <paramref name="cam"/> through their lens: perspective with their field of view, looking the way it
        /// looks, placed so the plane through <paramref name="planeCentre"/> facing it shows <paramref name="planeHeight"/>
        /// world units top to bottom (that plane exactly as through the orthographic camera, its transparent things sorted
        /// along the view as before); their world put round it, scaled, their lens on the camera. Returns how far the plane
        /// is from the lens (what lies b behind it shows distance / (distance + b) as big).
        /// </summary>
        public float Frame(Camera cam, Vector3 planeCentre, float planeHeight)
        {
            var turn = cam.transform.rotation;
            float distance = planeHeight * 0.5f / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
            var lens = planeCentre - turn * Vector3.forward * distance;
            cam.orthographic = false;
            cam.fieldOfView = Fov;
            cam.nearClipPlane = NearClip * Scale;
            cam.farClipPlane = distance * 1.05f + 50f;   // the picture 5 behind
            cam.transparencySortMode = TransparencySortMode.Orthographic;
            cam.transform.position = lens;
            var rootTurn = turn * Quaternion.Inverse(LensTurn);
            _root.SetPositionAndRotation(lens - rootTurn * (LensAt * Scale), rootTurn);
            _root.localScale = Vector3.one * Scale;
            return distance;
        }

        /// <summary>The panel comes in: placed above its plaques (<paramref name="guiWidth"/>: the HUD's width).</summary>
        public void Show(float guiWidth)
        {
            _guiWidth = guiWidth;
            for (int j = 0; j < 3; j++)
            {
                _scoreAt[j] = _thinkAt[j] = -1f;
                _stars[j] = 0;
            }
            _shown = true;
            _overlay = WantOldWay;
            _hidden = PerfSwitches.Get("judges3d") == "0";
            ApplyWay();
            Place();
            if (_dinoAnim != null) Play("Idle");
        }

        public void Hide()
        {
            if (!_shown) return;
            _shown = false;
            SetVisible(false);
        }

        /// <summary>Judge <paramref name="j"/> starts thinking (a hand to the chin, a drumroll from the game).</summary>
        public void Think(int j) => _thinkAt[j] = Time.unscaledTime;

        /// <summary>Judge <paramref name="j"/> raises the paddle with <paramref name="stars"/> and reacts.</summary>
        public void Score(int j, int stars)
        {
            _scoreAt[j] = Time.unscaledTime;
            _stars[j] = stars;
            if (j < 2 && _chibi[j] != null) _chibi[j].SetFace(stars >= 4 ? Chibi.Face.Happy : stars == 3 ? Chibi.Face.Grin : Chibi.Face.Smile);
            if (j == 2 && _dinoAnim != null) Play(stars >= 4 ? "Cheer" : stars == 3 ? "Dance" : "Wave");
        }

        void Play(string clip)
        {
            if (_dinoAnim == null || _dinoAnim.runtimeAnimatorController == null) return;
            if (_dinoPlaying == clip) return;
            _dinoPlaying = clip;
            _dinoAnim.CrossFadeInFixedTime(clip, 0.25f);
        }

        /// <summary>Puts each judge's waist at its place on the screen (HUD px, 1080 high), on their plane.</summary>
        void Place()
        {
            for (int j = 0; j < 3; j++)
            {
                if (_body[j] == null) continue;
                var ray = LensRay(new Vector2(_guiWidth * 0.5f + (j - 1) * Spacing, WaistY));
                var waist = ray.origin + ray.direction * (-ray.origin.z / Mathf.Max(1e-4f, ray.direction.z));
                // they face the camera, a little toward the middle (the player)
                float toward = (1 - j) * 12f;
                _body[j].localRotation = Quaternion.Euler(0f, 180f + toward, 0f);
                if (j < 2)
                {
                    _body[j].localScale = Vector3.one;
                    _body[j].localPosition = waist - Vector3.up * 0.72f;
                }
                else
                {
                    _body[j].localScale = Vector3.one * (1.38f / _dinoHeight);
                    _body[j].localPosition = waist - Vector3.up * 0.44f;
                }
            }
        }

        /// <summary>Poses the chibis this frame (the dino plays its clips).</summary>
        public void Update()
        {
            if (!_shown) return;
            // PerfLab: judgescam=overlay their own camera (the old way), judges3d=0 leaves the 3D judges out (the HUD's
            // desk and paddles stay), judges=full draws the chibis' full model (their price on the box)
            bool old = WantOldWay, hidden = PerfSwitches.Get("judges3d") == "0";
            if (old != _overlay || hidden != _hidden)
            {
                _overlay = old;
                _hidden = hidden;
                ApplyWay();
            }
            float t = Time.unscaledTime;
            for (int j = 0; j < 2; j++)
            {
                var c = _chibi[j];
                if (c == null) continue;
                c.Low = PerfSwitches.Get("judges") != "full";
                // the materials drawn last stay on whichever model shows (a chibi puts its own back when PerfLab's
                // chibilit changes)
                if (!_overlay && c.Renderer != null && c.Renderer.sharedMaterial != null && c.Renderer.sharedMaterial.renderQueue != Queue)
                    Requeue(c.Renderer, true);
                c.ResetPose();
                float sway = Mathf.Sin(t * 1.3f + j * 2f);
                c.TurnSpine(sway * 4f, -4f, Mathf.Sin(t * 0.9f + j) * 3f);
                float since = _scoreAt[j] >= 0f ? t - _scoreAt[j] : -1f;
                float thinking = _thinkAt[j] >= 0f && since < 0f ? t - _thinkAt[j] : -1f;
                var tr = _body[j];   // the holder: +Z toward the camera's side, +X the judge's right
                // points and offsets in the holder's frame (their world may be scaled: drawn by the mirror's camera)
                Vector3 Desk(float x, float lift = 0f) => tr.TransformPoint(new Vector3(x, 0.86f + lift, 0.32f));
                Vector3 pole = tr.rotation * new Vector3(0f, -1f, -0.4f);
                if (since >= 0f)
                {
                    // the paddle up (its right hand), the other cheering or clapping
                    float up = Mathf.SmoothStep(0f, 1f, since / 0.3f);
                    // the paddle held up beside the head, out to its right (the face stays in view)
                    var raised = new Vector3(0.85f, 1f, 0.3f);
                    var rest = new Vector3(0.3f, -0.6f, 0.6f);
                    c.AimArm(1, Vector3.Slerp(rest, raised, up));
                    if (_stars[j] >= 4)
                    {
                        float wave = Mathf.Sin(since * 10f) * 0.35f;
                        c.AimArm(0, new Vector3(-0.7f, 1f, 0.15f + wave));
                        c.TurnHead(Mathf.Sin(since * 6f) * 8f, -6f);
                    }
                    else if (_stars[j] == 3)
                    {
                        c.ReachArm(0, Desk(-0.05f, 0.12f + Mathf.Abs(Mathf.Sin(since * 9f)) * 0.08f), pole);
                        c.TurnHead(0f, Mathf.Sin(since * 7f) * 7f);
                    }
                    else
                    {
                        c.ReachArm(0, Desk(-0.16f), pole);
                        c.TurnHead((j == 0 ? -1f : 1f) * 10f, Mathf.Sin(since * 4f) * 6f);
                    }
                }
                else if (thinking >= 0f)
                {
                    // a hand to the chin, the head tilted: hmm...
                    c.ReachArm(1, c.HeadPosition + tr.TransformVector(new Vector3(0.06f, -0.2f, 0.12f)), pole);
                    c.ReachArm(0, Desk(-0.16f), pole);
                    c.TurnHead((j == 0 ? 1f : -1f) * 12f, 4f + Mathf.Sin(thinking * 3f) * 3f);
                }
                else
                {
                    // hands resting on the desk, watching the stage
                    c.ReachArm(0, Desk(-0.16f), pole);
                    c.ReachArm(1, Desk(0.16f), pole);
                    c.TurnHead((1 - j) * 8f + Mathf.Sin(t * 0.7f + j) * 5f, -4f);
                }
            }
            if (_body[2] != null && _scoreAt[2] >= 0f && t - _scoreAt[2] > 3.5f) Play("Idle");
        }

        /// <summary>Where judge <paramref name="j"/>'s paddle is held (HUD px, y down): the chibis' right mitten,
        /// the dino's right hand; and how far it is raised (0..1).</summary>
        public Vector2 PaddleAt(int j, out float raised)
        {
            float since = _scoreAt[j] >= 0f ? Time.unscaledTime - _scoreAt[j] : -1f;
            raised = since < 0f ? 0f : Mathf.SmoothStep(0f, 1f, since / 0.3f);
            if (_body[j] == null) return new Vector2(_guiWidth * 0.5f + (j - 1) * Spacing + 90f, WaistY - 260f * raised);
            Vector3 world = j < 2 && _chibi[j] != null ? _chibi[j].HandCenter(1)
                : _dinoHand != null ? _dinoHand.position : _body[j].TransformPoint(new Vector3(0.55f, 1.15f + 0.35f * raised, 0f));
            return Gui(world);
        }

        /// <summary>The top of judge <paramref name="j"/>'s head on the screen (HUD px, y down): their speech bubble goes over it.</summary>
        public Vector2 HeadTop(int j)
        {
            if (_body[j] == null) return new Vector2(_guiWidth * 0.5f + (j - 1) * Spacing, WaistY - 320f);
            Vector3 world = j < 2 && _chibi[j] != null ? _chibi[j].HeadPosition + _root.TransformVector(Vector3.up * 0.32f)
                : _body[j].TransformPoint(Vector3.up * _dinoHeight);
            return Gui(world);
        }

        /// <summary>The ray from their lens through a HUD point (px, 1080 high, y down), in their little world: what their
        /// camera's ScreenPointToRay gave, whichever camera draws them.</summary>
        Ray LensRay(Vector2 gui)
        {
            float tan = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad), s = Screen.height / 1080f;
            float x = gui.x * s / Mathf.Max(1, Screen.width) * 2f - 1f, y = 1f - gui.y / 1080f * 2f;
            return new Ray(LensAt, (LensTurn * new Vector3(x * tan * Aspect, y * tan, 1f)).normalized);
        }

        /// <summary>A point of theirs (world) on the screen through their lens: HUD px, 1080 high, y down.</summary>
        Vector2 Gui(Vector3 world)
        {
            var v = Quaternion.Inverse(LensTurn) * (_root.InverseTransformPoint(world) - LensAt);
            float tan = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad), z = Mathf.Max(1e-4f, v.z), s = Screen.height / 1080f;
            float x = 0.5f + 0.5f * v.x / (z * tan * Aspect), y = 0.5f + 0.5f * v.y / (z * tan);
            return new Vector2(x * Screen.width / s, (1f - y) * 1080f);
        }

        static float Aspect => Screen.width / (float)Mathf.Max(1, Screen.height);

        public void Dispose()
        {
            Hide();
            if (_root != null) Object.Destroy(_root.gameObject);
            foreach (var copy in _queued.Values)
                if (copy != null) Object.Destroy(copy);
            _queued.Clear();
            _ownOf.Clear();
        }
    }
}
