using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;
using Joint = MoveIt.Motion.Joint;
using Random = UnityEngine.Random;

namespace MoveIt.Games.Dress
{
    /// <summary>
    /// "Vishu!": dress up on yourself. The screen is a mirror (the camera picture, framed on the player like Pikturo's
    /// camera mode), and the clothes are on the body: real 3D garments (<see cref="Wardrobe"/>, art/dress) carried by the
    /// joints the camera sees (<see cref="OutfitBody"/>), drawn for the exact moment of the camera picture on the screen
    /// (<see cref="OutfitTracker"/>), with skirts, capes and hair swinging and wings beating.
    ///
    /// Modelled on the camera dress-up mirrors (Barbie's Kinect "Dream Closet": browse the closet with the hands, the
    /// outfit scaled onto the body, a photo; the Disney / Zero10 princess mirror: dresses with animated magic) and the
    /// top dress-up games (Dress to Impress: a theme, a timer, the runway with poses, star ratings; Style Savvy and
    /// Love Nikki: themes judged by what fits; Barbie Fashion Closet: mix and match, then a photo).
    ///
    /// Mirror (the default): categories on the left, the category's items on the right, magic / surprise / show /
    /// photo / clear on top, all pressed by holding a hand on them (or the remote: arrows move, OK presses). Choosing
    /// the worn item again changes its colour. The fashion show: a theme, a minute to dress for it, then the runway
    /// (three poses the camera checks) and three judges with stars; stars unlock the magic fabrics.
    /// </summary>
    public sealed partial class DressGame : MonoBehaviour
    {
        public enum Mode { Mirror, ShowIntro, ShowDressing, ShowWalk, ShowJudges, ShowResults }

        public enum Kind { Slot, Item, Magic, Surprise, Show, Ready, Photo, Remove, Again, Leave }

        public sealed class Button
        {
            public Kind Kind;
            public int Index;
            /// <summary>Centre and radius in HUD pixels (1080 high, y down), placed every frame from the offset.</summary>
            public Vector2 Center;
            public float Radius;
            /// <summary>Where it sits, in torso lengths from the shoulder centre (x right, y up), and its size.</summary>
            public Vector2 Offset;
            public float Size = 1f;
            public bool Big;
        }

        sealed class Hand
        {
            public Joint Shoulder, Elbow, Wrist;
            public Color Tint;
            public Vector2 Position;
            /// <summary>How fast the cursor moves (HUD pixels a second, smoothed): a hand passing over a bubble isn't pressing it.</summary>
            public float Speed;
            public bool Visible, Seen;
            public Button Hover;
            public float Dwell;
            public bool Pressed;
        }

        [Header("Scene")]
        [SerializeField] Camera cam;
        [SerializeField, Tooltip("Tundu/Dress: the garments")] Material garmentMaterial;
        [SerializeField, Tooltip("Tundu/DressBody: the doll, or the clothes' shade on a player")] Material bodyMaterial;
        [SerializeField, Tooltip("Tundu/DressPerson: the camera's picture in the player's shape")] Material personMaterial;
        [SerializeField, Tooltip("Tundu/DressBackdrop: the painted room")] Material roomMaterial;
        [SerializeField, Tooltip("Tundu/Fx (particles, a balloon's string)")] Material fxMaterial;
        [SerializeField, Tooltip("Hidden/Tundu/MirrorPrep: takes the grain out of the camera's picture")] Material cleanMaterial;

        [Header("The garments (art/dress/run.sh --export)")]
        [SerializeField] TextAsset wardrobeJson;
        [SerializeField] TextAsset wardrobeMeshes;
        [SerializeField, Tooltip("A picture an item, named like it")] Texture2D[] garmentPictures;

        [Header("Interface art (tools/dress/hud_art.py)")]
        [SerializeField] TextAsset uiJson;
        [SerializeField] Texture2D uiSheet, fxSheet;
        [SerializeField, Tooltip("The show's sheet (tools/dress/hud_art.py): the runway, the judges, the cover")] Texture2D showSheet;
        [SerializeField, Tooltip("The painted boutique (hud_art.py): the doll's room, and the room round the player in the mirror")]
        Texture2D boutique;
        [SerializeField, Tooltip("The stage behind the runway (art/dress/room.py)")] Texture2D stage;
        [SerializeField, Tooltip("The same with its curtains drawn aside and its darker edges (hud_art.py)")] Texture2D stageOpen;

        [Header("Judges: Mimi and Lumi are chibis, Dino comes from Vrapo!")]
        [SerializeField] GameObject dinoModel;
        [SerializeField] RuntimeAnimatorController dinoController;
        [SerializeField] Material dinoMaterial;

        [Header("Hands")]
        [SerializeField, Tooltip("Seconds a hand must stay on a bubble to press it.")] float dwellSeconds = 0.6f;
        [SerializeField, Tooltip("Hold time for bubbles that change a lot (photo, show, clear).")] float bigDwellSeconds = 1f;
        [SerializeField, Tooltip("An arm within this many degrees of hanging straight down is resting (no cursor).")] float restAngle = 30f;

        [Header("Framing (torso lengths, like Pikturo's camera mode)")]
        [SerializeField] float belowHips = 1f;
        [SerializeField] float aboveShoulders = 1.3f;
        [SerializeField, Tooltip("The picture re-frames only when the player is this far (torso lengths) from where the framing put them.")]
        float reframeAfter = 0.55f;

        [Header("Tracking")]
        [SerializeField, Tooltip("Camera frames the picture waits for the poses after it (OutfitTracker): the clothes then neither shake nor trail the body.")]
        int lookaheadFrames = 2;

        [Header("Fashion show")]
        [SerializeField] float dressSeconds = 60f;
        [SerializeField] float poseSeconds = 7f;
        [SerializeField, Tooltip("A pose counts once held this long.")] float poseHold = 0.5f;
        [SerializeField] int posesPerShow = 3;

        [Header("Photos")]
        [SerializeField] int keepPhotos = 60;

        public Mode CurrentMode { get; private set; } = Mode.Mirror;
        public DressLook Look { get; } = new DressLook();
        public DressProgress Progress { get; private set; } = new DressProgress();
        public Slot Category { get; private set; } = Slot.Top;
        public Theme ShowTheme { get; private set; }
        public Verdict[] Verdicts { get; private set; }
        public int ShowStars { get; private set; }
        public float[] PoseScores { get; private set; }
        public ShowPose[] Poses { get; private set; }
        public int PoseIndex { get; private set; }
        public string LastPhoto { get; private set; }
        public Rect Crop => _crop;
        public OutfitPose Pose => _pose;
        public OutfitRenderer Outfit => _outfit;
        public CameraFeed Feed => _feed;
        public bool ShowingDoll => _doll;
        public IReadOnlyList<Button> Buttons => _buttons;
        public OutfitArt Art => _art;
        public Wardrobe Clothes => _wardrobe;
        public bool RightHandHolds { get; private set; } = true;

        const string LookKey = "dress.look", ProgressKey = "dress.progress", HandKey = "dress.rightHand";
        const float ImageUnits = 1000f;

        OutfitArt _art;
        Wardrobe _wardrobe;
        WardrobeThumbs _thumbs;
        OutfitRenderer _outfit;
        DressFx _fx;
        CameraFeed _feed;
        MotionDebugOverlay _mirror;
        bool _mirrorWasVisible;
        Material _room;
        StageBeams _beams;
        /// <summary>The show's stage with its curtains drawn aside is one picture now (else the HUD draws the curtains).</summary>
        bool _stageOpen;
        MirrorLook _clean;
        int _requestWidthBefore;
        RenderTexture _roomLight;
        float _roomLightAt;
        static readonly int RoomLightId = Shader.PropertyToID("_TunduAmbient"), RoomLightOnId = Shader.PropertyToID("_TunduAmbientOn");
        Transform _pictureQuad;
        readonly OutfitPose _pose = new OutfitPose();
        readonly OutfitMotion _motion = new OutfitMotion();
        readonly OutfitTracker _tracker = new OutfitTracker();
        readonly Vector2[] _fitJoints = new Vector2[Skeleton.JointCount];
        readonly float[] _vis = new float[Skeleton.JointCount];
        readonly Vector2[] _camJoints = new Vector2[Skeleton.JointCount];
        readonly float[] _flash = new float[DressCatalog.SlotCount], _pop = new float[DressCatalog.SlotCount];
        readonly bool[] _poofPending = new bool[DressCatalog.SlotCount];
        readonly Hand _left = new Hand { Shoulder = Joint.LeftShoulder, Elbow = Joint.LeftElbow, Wrist = Joint.LeftWrist };
        readonly Hand _right = new Hand { Shoulder = Joint.RightShoulder, Elbow = Joint.RightElbow, Wrist = Joint.RightWrist };
        readonly List<Button> _buttons = new List<Button>();
        readonly System.Random _rng = new System.Random();
        Rect _crop = new Rect(0f, 0f, 16f / 9f, 1f);
        bool _doll = true, _layoutDirty = true, _remoteFocus, _saveLook;
        float _guiWidth, _unit = 327f;
        Vector2 _anchor;
        double _lastSample, _lastShown, _handSampleTime;
        int _focus;
        Mode _laidOutFor = (Mode)(-1);
        string _toast;
        float _toastUntil, _flashScreen, _modeTime, _countdown = -1f, _introUntil, _lastActivity;
        float _poseHeld, _poseBest, _poseDoneAt = -1f, _tick;
        bool _poseDone, _runwayPhoto;
        List<Finish> _unlocked = new List<Finish>();
        int _photoCount;
        Theme _lastTheme = (Theme)(-1);

        string PhotoDir => Path.Combine(Application.persistentDataPath, "Photos");

        /// <summary>Pixels (HUD) per torso length at the target framing, and where the shoulders sit.</summary>
        float UnitPx => 1080f / (belowHips + 1f + aboveShoulders);
        Vector2 ShoulderPx => new Vector2(_guiWidth * 0.5f, aboveShoulders * UnitPx);

        // ---------------------------------------------------------------- lifecycle

        void Start()
        {
            SmoothEdges(true);
            _art = OutfitArt.Load(uiJson, uiSheet, fxSheet, showSheet);
            _wardrobe = new Wardrobe(wardrobeJson, wardrobeMeshes, garmentPictures);
            useGUILayout = false;
            MakeBatches();
            _outfit = new OutfitRenderer(_wardrobe, garmentMaterial, bodyMaterial, personMaterial, fxMaterial, transform);
            _thumbs = new WardrobeThumbs(_wardrobe, garmentMaterial);
            _fx = new DressFx(transform, fxMaterial, fxSheet);
            _clean = new MirrorLook(cleanMaterial);
            _room = new Material(roomMaterial) { renderQueue = OutfitRenderer.RoomQueue - 1 };
            _orthoNear = cam.nearClipPlane;
            _orthoFar = cam.farClipPlane;
            _judges = new DressJudges(cam, transform, dinoModel, dinoController, dinoMaterial);
            _pictureQuad = MakeQuad("The room", _room);
            _beams = new StageBeams(_pictureQuad, fxMaterial, OutfitRenderer.RoomQueue);

            _mirror = MotionSystem.Instance != null ? MotionSystem.Instance.GetComponent<MotionDebugOverlay>() : null;
            if (_mirror != null)
            {
                _mirrorWasVisible = _mirror.Visible;
                _mirror.Visible = false;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            // the camera's own width (the box runs it at 1024 x 768 for the pose AI): the picture fills the TV, 640 was
            // blown up more than 2x
            _requestWidthBefore = CameraFeed.RequestWidth;
            CameraFeed.RequestWidth = 1024;
#endif
            _feed = CameraFeed.Request();
            _feed.History = 6;
            _tracker.Lookahead = lookaheadFrames;
            _pose.Prefiltered = true;
            Progress = DressProgress.Load(PlayerPrefs.GetString(ProgressKey, ""));
            var saved = DressLook.Load(PlayerPrefs.GetString(LookKey, ""), Progress.Finishes);
            Look.CopyFrom(saved);
#if UNITY_EDITOR
            // hands-off checks (like DevCapture): Temp/moveit_dress_look.txt holds a look to start in (DressLook.Save format)
            string lookFile = Path.Combine(Application.dataPath, "../Temp/moveit_dress_look.txt");
            if (File.Exists(lookFile)) Look.CopyFrom(DressLook.Load(File.ReadAllText(lookFile).Trim(), DressCatalog.FinishStars.Length));
#endif
            RightHandHolds = PlayerPrefs.GetInt(HandKey, 1) == 1;
            _outfit.RightHandHolds = RightHandHolds;
            _left.Tint = Brand.Current.PlayerColor(1);
            _right.Tint = Brand.Current.PlayerColor(0);
            _photoCount = Directory.Exists(PhotoDir) ? Directory.GetFiles(PhotoDir, "*.png").Length : 0;
            _introUntil = Time.unscaledTime + 8f;
            _lastActivity = Time.unscaledTime;
            for (int s = 0; s < _pop.Length; s++) _pop[s] = 1f;
            GameAudio.PlayMusic("dress");
            Debug.Log($"[Dress] Ready: {_wardrobe.PieceCount} pieces, {DressCatalog.All.Count()} items, stars {Progress.Stars}, finishes {Progress.Finishes}");
        }

        /// <summary>The garments are real meshes: their edges need smoothing (four samples a pixel; the chip keeps them in its tiles). PerfLab: msaa=1|2|4.</summary>
        void SmoothEdges(bool on)
        {
            if (!(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)) return;
            if (on)
            {
                _samplesBefore = urp.msaaSampleCount;
                urp.msaaSampleCount = int.TryParse(PerfSwitches.Get("msaa"), out int n) ? n : 4;
            }
            else if (_samplesBefore > 0) urp.msaaSampleCount = _samplesBefore;
            QualitySettings.antiAliasing = urp.msaaSampleCount > 1 ? urp.msaaSampleCount : 0;       // the screen itself: the camera draws straight into it
        }
        int _samplesBefore;

        void OnDestroy()
        {
            SmoothEdges(false);
            SaveLook();
            if (_feed != null)
            {
                _feed.ShowAt = 0;
                _feed.History = 1;
                CameraFeed.Release();
            }
            _feed = null;
            if (_mirror != null) _mirror.Visible = _mirrorWasVisible;
            _outfit?.Dispose();
            _thumbs?.Dispose();
            _wardrobe?.Dispose();
            _clean?.Dispose();
            DisposeBatches();
            _judges?.Dispose();
            if (_photoPreview != null) _photoPreview.Release();
            if (_coverPhoto != null) _coverPhoto.Release();
            if (_requestWidthBefore > 0) CameraFeed.RequestWidth = _requestWidthBefore;
            _fx?.Dispose();
            if (_room != null) Destroy(_room);
            _beams?.Dispose();
            Shader.SetGlobalFloat(RoomLightOnId, 0f);
            if (_roomLight != null) _roomLight.Release();
        }

        void Update()
        {
            if (GameNavigation.HandleCommonKeys(CurrentMode != Mode.Mirror)) return;
            // the doll posing for nobody rests when nobody's there (BoxGraphics.MayRest)
            if (_doll && CurrentMode == Mode.Mirror) BoxGraphics.MayRest();
            float dt = Time.unscaledDeltaTime;
            _modeTime += dt;
            _guiWidth = Screen.width / (Screen.height / 1080f);
            FitCamera();
            var body = MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null;
            if (body != null && !body.IsTracking) body = null;
            FeedPose(body, dt);
            UpdateFraming(body, dt);
            UpdatePicture(body);
            UpdateRoomLight();
            _motion.Update(_pose, dt);
            Layout(body, dt);
            UpdateHands(body, dt);
            HandleKeys();
            HoldShowPart();
            UpdateMode(body, dt);
            Animate(dt);
            var toWorld = ToWorld();
            _thumbs.Tidy();
            if (CurrentMode == Mode.Mirror || CurrentMode == Mode.ShowDressing) _thumbs.Update(Look);
            _outfit.Build(Look, _pose, _motion, _flash, _pop, _dollUnder, _personShown, toWorld);
            _fx.ToWorld = toWorld;
            for (int s = 0; s < DressCatalog.SlotCount; s++)
                if (_poofPending[s] && _outfit.SlotDrawn[s] && _pop[s] >= 0f)
                {
                    _poofPending[s] = false;
                    DressCatalog.Rgb(Math.Max(0, Look.ColorOf((Slot)s)), out float r, out float g, out float b);
                    _fx.Poof(_outfit.SlotCenter[s], new Color(r, g, b), Mathf.Clamp(_pose.T * toWorld.m00 / 300f, 0.6f, 1.4f));
                }
            _fx.Tick(_outfit, _pose, Look.Effect, dt, _guiWidth);
            _judges?.Update();
            // the judges came or went this frame (or PerfLab's judgescam changed who draws them): the camera follows now
            if ((_judges != null && _judges.DrawnByMain) != _framedForJudges) FitCamera();
            if (_saveLook)
            {
                _saveLook = false;
                SaveLook();
            }
        }

        void SaveLook()
        {
            PlayerPrefs.SetString(LookKey, Look.Save());
            PlayerPrefs.Save();
        }

        // ---------------------------------------------------------------- the camera picture and the body

        void FitCamera()
        {
            _pictureQuad.position = new Vector3(_guiWidth * 0.5f, 540f, 5f);
            _pictureQuad.localScale = new Vector3(_guiWidth, 1080f, 1f);
            _framedForJudges = _judges != null && _judges.DrawnByMain;
            if (_framedForJudges)
            {
                // the 3D judges are drawn by this camera, through their lens (perspective; no second camera): the clothes'
                // plane (z 0) shows exactly as through the orthographic camera (DressJudges.Frame), the picture 5 units
                // behind it is drawn that much bigger, so it still fills the screen exactly and lies under the clothes as before
                float d = _judges.Frame(cam, new Vector3(_guiWidth * 0.5f, 540f, 0f), 1080f);
                float k = (d + 5f) / d;
                _pictureQuad.localScale = new Vector3(_guiWidth * k, 1080f * k, 1f);
                return;
            }
            cam.orthographic = true;
            cam.orthographicSize = 540f;
            cam.nearClipPlane = _orthoNear;
            cam.farClipPlane = _orthoFar;
            cam.transparencySortMode = TransparencySortMode.Default;
            cam.transform.position = new Vector3(_guiWidth * 0.5f, 540f, -10f);
        }

        /// <summary>The scene's clip planes for the orthographic camera, and whether it last looked through the judges' lens.</summary>
        float _orthoNear = 0.1f, _orthoFar = 100f;
        bool _framedForJudges;

        /// <summary>The picture's space (1000 per picture height, y up) -> the screen, through the framing.</summary>
        Matrix4x4 ToWorld()
        {
            float k = 1080f / (_crop.height * ImageUnits);
            return Matrix4x4.TRS(new Vector3(-_crop.xMin * ImageUnits * k, -_crop.yMin * ImageUnits * k, 0f), Quaternion.identity, new Vector3(k, k, 1f));
        }

        /// <summary>
        /// Framed on the player from the knees to above the head (the hands reach the bubbles). The framing stays put
        /// while the player sways, steps a little or reaches for a bubble (a moving picture moves the bubbles and the
        /// clothes with it: players saw the screen "moving around"); only when they are clearly elsewhere (more than
        /// <see cref="reframeAfter"/> torso lengths away, or a fifth nearer or farther) does it glide over to them, then
        /// stays put again. It never starts moving while a hand is pressing something or a photo is being taken.
        /// </summary>
        void UpdateFraming(Body body, float dt)
        {
            float imageAspect = body != null ? body.Aspect : _feed != null && _feed.HasFrame ? _feed.Aspect : 16f / 9f;
            float screenAspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            bool player = !_doll && _pose.Valid;
            if (player)
            {
                Vector2 shoulders = _pose.ShoulderC / ImageUnits;
                float unit = Mathf.Max(_pose.T / ImageUnits, 0.02f);
                _playerGoneFor = 0f;
                if (!_framed)
                {
                    _framed = true;
                    _reframing = false;
                    _refShoulder = shoulders;
                    _refUnit = unit;
                }
                bool hold = _left.Hover != null || _right.Hover != null || _countdown >= 0f;
                bool away = Vector2.Distance(shoulders, _refShoulder) > reframeAfter * _refUnit || Mathf.Abs(unit / _refUnit - 1f) > 0.2f;
                if (!_reframing && !hold && away)
                {
                    _reframing = true;
                    Debug.Log($"[Dress] Re-framing: shoulders {shoulders} (were {_refShoulder}), torso {unit:0.000} (was {_refUnit:0.000})");
                }
                if (_reframing)
                {
                    _refShoulder = Vector2.SmoothDamp(_refShoulder, shoulders, ref _refVelocity, 0.32f, Mathf.Infinity, dt);
                    _refUnit = Mathf.SmoothDamp(_refUnit, unit, ref _refUnitVelocity, 0.32f, Mathf.Infinity, dt);
                    if (Vector2.Distance(_refShoulder, shoulders) < 0.03f * unit && Mathf.Abs(_refUnit / unit - 1f) < 0.01f)
                    {
                        _reframing = false;
                        _refVelocity = Vector2.zero;
                        _refUnitVelocity = 0f;
                    }
                }
            }
            else if (_framed && (_playerGoneFor += dt) > 3f)
            {
                _framed = false;   // nobody for a while: the whole picture (and the paper doll in it)
                _reframing = false;
            }
            _crop = _framed ? FrameOn(_refShoulder, _refUnit, imageAspect, screenAspect) : Fit(imageAspect * 0.5f, 0.5f, 1f, imageAspect, screenAspect);
        }

        /// <summary>The framing for shoulders at <paramref name="shoulders"/> (view space) with a torso of <paramref name="unit"/>.</summary>
        Rect FrameOn(Vector2 shoulders, float unit, float imageAspect, float screenAspect)
        {
            float bottom = shoulders.y - (1f + belowHips) * unit, top = shoulders.y + aboveShoulders * unit;
            return Fit(shoulders.x, (top + bottom) * 0.5f, top - bottom, imageAspect, screenAspect);
        }

        // the framing's reference: where the shoulders were (view space) and the torso's length when it was set
        Vector2 _refShoulder, _refVelocity;
        float _refUnit = 0.25f, _refUnitVelocity, _playerGoneFor;
        bool _framed, _reframing;

        static Rect Fit(float cx, float cy, float height, float imageAspect, float screenAspect)
        {
            float h = Mathf.Min(height, 1f), w = h * screenAspect;
            if (w > imageAspect)
            {
                w = imageAspect;
                h = w / screenAspect;
            }
            return new Rect(Mathf.Clamp(cx - w * 0.5f, 0f, imageAspect - w), Mathf.Clamp(cy - h * 0.5f, 0f, 1f - h), w, h);
        }

        /// <summary>
        /// What's behind the clothes. The room: the painted boutique, on the runway the stage; nothing else is drawn over the whole screen. Someone in front of
        /// the camera: their own picture, cut out softly round their joints (<see cref="OutfitRenderer"/>) and brightened, fading in as they step in;
        /// the camera's room is never shown.
        /// </summary>
        void UpdatePicture(Body body)
        {
            bool live = _feed != null && _feed.IsLive;
            bool onStage = CurrentMode == Mode.ShowWalk || CurrentMode == Mode.ShowJudges || CurrentMode == Mode.ShowResults;
            // the curtains drawn aside: the picture that has them, and the darker edges, in it (on a 16:9 screen, where it fits exactly)
            _stageOpen = onStage && stageOpen != null && (CurrentMode != Mode.ShowWalk || _modeTime > 1.25f) && Mathf.Abs(_guiWidth - 1920f) < 8f;
            _room.SetTexture("_BaseMap", _stageOpen ? stageOpen : onStage && stage != null ? stage : boutique);
            _beams.Show(onStage && !PerfSwitches.Get("stagehide").Contains("spots"), CurrentMode == Mode.ShowWalk ? Mathf.Clamp01((_modeTime - 0.4f) / 0.9f) : 1f, _guiWidth);
            // darker edges: the dressing-room mirror's, deeper on the stage
            bool mirror = CurrentMode == Mode.Mirror || CurrentMode == Mode.ShowDressing || CurrentMode == Mode.ShowIntro;
            _room.SetColor("_VignetteColor", onStage ? new Color(0.08f, 0.03f, 0.12f, _stageOpen ? 0f : 1f) : new Color(16f / 255f, 18f / 255f, 48f / 255f, mirror ? 0.8f : 0f));

            _personShown = Mathf.MoveTowards(_personShown, live && !_doll ? 1f : 0f, Time.unscaledDeltaTime / 0.5f);
            if (!live || _doll || !_pose.Valid) return;
            float imageAspect = _imageAspect = body != null ? body.Aspect : _feed.Aspect;
            Texture tex = _feed.Texture;
            if (PerfSwitches.Get("denoise") != "0")     // PerfLab: the picture as it comes
            {
                // only the part of the picture the player is in, in its texture coordinates (mirrored: see the offset below)
                Vector2 min = _pose.HeadCenter, max = min;
                foreach (var p in _pose.J)
                {
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
                float m = 0.42f * _pose.T;
                float x0 = Mathf.Max((min.x - m) / ImageUnits, _crop.xMin), x1 = Mathf.Min((max.x + m) / ImageUnits, _crop.xMax);
                float y0 = Mathf.Max((min.y - m) / ImageUnits, _crop.yMin), y1 = Mathf.Min((max.y + m) / ImageUnits, _crop.yMax);
                _clean.NewFrame(_feed.Texture, _feed.CaptureTime, Rect.MinMaxRect(1f - x1 / imageAspect, y0, 1f - x0 / imageAspect, y1));
                if (_clean.Picture != null) tex = _clean.Picture;
            }
            var person = _outfit.Person;
            person.SetTexture("_BaseMap", tex);
            person.SetTextureScale("_BaseMap", new Vector2(-_crop.width / imageAspect, _crop.height));
            person.SetTextureOffset("_BaseMap", new Vector2(1f - _crop.xMin / imageAspect, _crop.yMin));
            person.SetVector("_Screen", new Vector4(1f / Mathf.Max(1f, _guiWidth), 1f / 1080f, 0f, 0f));
            person.SetFloat("_Show", _personShown);
        }

        /// <summary>How much of the player's picture shows (0..1, eased in <see cref="UpdatePicture"/>).</summary>
        float _personShown;
        float _imageAspect = 4f / 3f;
        DressJudges _judges;

        /// <summary>The camera picture's average colour, for the clothes' light (Tundu/Outfit): a small copy, ten
        /// times a second, whose last mip level is the average; and the light on the player, for their own picture.</summary>
        void UpdateRoomLight()
        {
            bool live = _feed != null && _feed.IsLive && !_doll;
            Shader.SetGlobalFloat(RoomLightOnId, live ? 1f : 0f);
            if (!live || Time.unscaledTime < _roomLightAt) return;
            _roomLightAt = Time.unscaledTime + 0.1f;
            if (_roomLight == null)
            {
                _roomLight = new RenderTexture(64, 48, 0, RenderTextureFormat.ARGB32)
                {
                    name = "Room light", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                };
                _roomLight.Create();
                Shader.SetGlobalTexture(RoomLightId, _roomLight);
            }
            Graphics.Blit(_feed.Texture, _roomLight);
            if (_pose.Valid) _clean.Meter(_roomLight, new Vector2(1f - _pose.SkullCenter.x / ImageUnits / _imageAspect, _pose.SkullCenter.y / ImageUnits), 0.2f);
        }

        /// <summary>
        /// The body the clothes are drawn on: the player's joints fitted for the moment of the camera picture on the
        /// screen (<see cref="OutfitTracker"/>: the picture waits a couple of camera frames for the poses after it, so the
        /// joints come from both sides of its moment: no shaking, no trailing), or the paper doll when nobody is there (it
        /// is also drawn under the clothes while the camera picture is missing).
        /// </summary>
        void FeedPose(Body body, float dt)
        {
            if (body != null && body.SampleTime != _lastSample)
            {
                _lastSample = body.SampleTime;
                _tracker.Add(body.SampleTime, body.Raw, body.Visibility, body.HasWorld ? body.RawWorld : null);
            }
            bool tracking = body != null && _tracker.Count > 0;
            if (_feed != null)
            {
                // the newest picture captured by the moment the poses reach (a few ms of slack for the clocks' rounding)
                _feed.ShowAt = tracking ? (long)Math.Round(_tracker.ShowTime * 1000.0) + 4 : 0;
                _feed.Pump();
            }
            bool live = _feed != null && _feed.IsLive;
            if (tracking)
            {
                if (_doll)
                {
                    _doll = false;
                    _pose.FrontYaw = PlayerFrontYaw;
                    _pose.FrontHeadYaw = PlayerFrontHeadYaw;
                    _pose.Reset();
                    _motion.Reset();
                    _lastShown = 0;
                    _wakeUp = true;   // the mirror wakes up: the outfit rises onto the player with the transformation's light
                    Debug.Log($"[Dress] Player seen (camera picture {(live ? "on" : "not yet")})");
                }
                double t = live ? _feed.CaptureTime / 1000.0 : _tracker.ShowTime;
                if (live && (t < _tracker.Oldest - 0.5 || t > _tracker.Newest + 0.5)) t = _tracker.ShowTime;   // clocks apart
                if (t != _lastShown)
                {
                    _tracker.At(t, _fitJoints, _vis);
                    for (int i = 0; i < _camJoints.Length; i++) _camJoints[i] = _fitJoints[i] * ImageUnits;
                    float camDt = _lastShown > 0 ? Mathf.Clamp((float)(t - _lastShown), 0.001f, 0.2f) : 0f;
                    // the body's turn from the camera AI's depth estimates, when it sends world joints
                    float worldYaw = _tracker.WorldYawAt(t, out float yaw) ? yaw : float.NaN;
                    _pose.Update(_camJoints, _vis, camDt, worldYaw);
                    _lastShown = t;
                    if (_wakeUp && _pose.Valid)
                    {
                        _wakeUp = false;
                        for (int s = 0; s < DressCatalog.SlotCount; s++)
                        {
                            if (!Look.IsWorn((Slot)s)) continue;
                            _flash[s] = 1f;
                            _pop[s] = -RiseAt[s] * 1.1f / 0.38f;
                            _poofPending[s] = true;
                        }
                        Transformation();
                        GameAudio.Sfx("dress_magic", 0.8f, 1f, 0f);
                    }
                }
                _dollUnder = !live;
                return;
            }
            if (!_doll)
            {
                _doll = true;
                _pose.Reset();
                _motion.Reset();
                Debug.Log($"[Dress] Player gone ({_tracker.Swaps} side swaps put right so far)");
                _tracker.Clear();
            }
            _dollUnder = true;
            _pose.FrontYaw = _pose.FrontHeadYaw = 0.001f;       // she says exactly how she stands: no camera noise to forgive
            // the doll's routine in the boutique (poses, a wave, turns to show the outfit)
            float clock = float.IsNaN(DollClock) ? Time.unscaledTime : DollClock;
            float dollYaw = DollPoses.Joints(new Vector2((_crop.xMin + _crop.width * 0.5f) * ImageUnits, (_crop.yMin + _crop.height * 0.632f) * ImageUnits),
                                             _crop.height * ImageUnits * 0.200f, clock, _camJoints, _vis);
            // something new to wear just popped onto her: she's glad
            for (int s = 0; s < _pop.Length; s++)
                if (_poofPending[s] && _pop[s] >= 0f && Look.IsWorn((Slot)s)) _dollGiven = Time.unscaledTime - (_pop[s] < 1f ? 0f : DollPoses.Oh);   // (another colour: just the smile)
            (_outfit.Eyes, _outfit.Mouth) = DollPoses.Face(clock, Time.unscaledTime - _dollGiven);
            _pose.Update(_camJoints, _vis, dt, dollYaw);
        }

        /// <summary>Draw the paper doll under the clothes (nobody there, or no camera picture yet).</summary>
        bool _dollUnder = true;
        static readonly float PlayerFrontYaw = new OutfitPose().FrontYaw, PlayerFrontHeadYaw = new OutfitPose().FrontHeadYaw;
        /// <summary>When the doll was last given something to wear (her face shows it).</summary>
        float _dollGiven = -99f;
        /// <summary>Holds the doll at this second of her routine (tests, pictures); NaN = the clock.</summary>
        [NonSerialized] public float DollClock = float.NaN;
        /// <summary>A player was just seen: their outfit rises onto them with the transformation's light.</summary>
        bool _wakeUp;

        // ---------------------------------------------------------------- hands

        /// <summary>
        /// The hands' cursors, on the hands in the picture: from the fitted pose (<see cref="OutfitTracker"/>), so they are
        /// as steady as the clothes and exactly where the picture shows the hands. A hand presses the bubble it rests on
        /// (<see cref="Dwell"/>); a hand hanging at the side has no cursor.
        /// </summary>
        void UpdateHands(Body body, float dt)
        {
            bool interactive = CurrentMode == Mode.Mirror || CurrentMode == Mode.ShowDressing || CurrentMode == Mode.ShowResults;
            foreach (var hand in new[] { _left, _right })
            {
                bool tracked = false;
                if (!_doll && _pose.Valid)
                {
                    float seen = _pose.Seen[(int)hand.Wrist];
                    hand.Seen = hand.Seen ? seen > 0.3f : seen > 0.6f;
                    tracked = hand.Seen;
                }
                if (tracked)
                {
                    // the fingertips: the wrist carried on along the forearm (as far as the elbow is seen)
                    Vector2 w = _pose.J[(int)hand.Wrist], e = _pose.J[(int)hand.Elbow];
                    Vector2 tip = w + (w - e) * (0.3f * _pose.Seen[(int)hand.Elbow]);
                    Vector2 p = ToGui(tip / ImageUnits);
                    float speed = hand.Visible && dt > 0f ? Vector2.Distance(p, hand.Position) / dt : 0f;
                    hand.Speed = Mathf.Lerp(hand.Speed, speed, 1f - Mathf.Exp(-dt / 0.12f));
                    hand.Position = p;
                }
                else
                {
                    hand.Seen = false;
                    hand.Speed = 0f;
                }
                hand.Visible = tracked && interactive && !IsResting(hand);
                Dwell(hand, hand.Visible ? ButtonAt(hand.Position, hand.Hover) : null, dt);
            }
            // development without a camera: the mouse hovers and clicks
            var mouse = Mouse.current;
            if (mouse != null && (body == null || MotionSystem.Instance == null || !MotionSystem.Instance.IsConnected))
            {
                Vector2 m = mouse.position.ReadValue();
                Vector2 gui = new Vector2(m.x / Screen.height * 1080f, 1080f - m.y / Screen.height * 1080f);
                if (mouse.leftButton.wasPressedThisFrame && interactive)
                {
                    var b = ButtonAt(gui, null);
                    if (b != null) Press(b);
                }
            }
        }

        Vector2 ToGui(Vector2 view)
        {
            if (_crop.height <= 0f) return default;
            return new Vector2((view.x - _crop.xMin) / _crop.width * _guiWidth, (1f - (view.y - _crop.yMin) / _crop.height) * 1080f);
        }

        /// <summary>An arm hanging straight down (within <see cref="restAngle"/> of it, stretched) is resting: no cursor.</summary>
        bool IsResting(Hand hand)
        {
            if (_pose.Seen[(int)hand.Elbow] < 0.3f) return false;
            Vector2 s = _pose.J[(int)hand.Shoulder], e = _pose.J[(int)hand.Elbow], w = _pose.J[(int)hand.Wrist];
            if (Vector2.Angle(e - s, Vector2.down) >= restAngle || Vector2.Angle(w - e, Vector2.down) >= restAngle) return false;
            return Vector2.Distance(s, w) >= 0.85f * _pose.T;
        }

        /// <summary>The bubble under <paramref name="gui"/>: a little bigger than it looks, and bigger still for the
        /// bubble the hand is already on (it doesn't slip off with the hand's small wobbles).</summary>
        Button ButtonAt(Vector2 gui, Button current)
        {
            if (current != null && _buttons.Contains(current) && Vector2.Distance(gui, current.Center) <= current.Radius * 1.5f) return current;
            Button best = null;
            float bestD = float.MaxValue;
            foreach (var b in _buttons)
            {
                float d = Vector2.Distance(gui, b.Center);
                if (d <= b.Radius * 1.15f && d < bestD)
                {
                    bestD = d;
                    best = b;
                }
            }
            return best;
        }

        /// <summary>
        /// Holding a hand on a bubble presses it. The time only runs while the hand is nearly still on it (a hand on its
        /// way somewhere passes over bubbles: players found them pressing by themselves); it pauses while the hand moves
        /// and starts over on another bubble.
        /// </summary>
        void Dwell(Hand hand, Button button, float dt)
        {
            if (button != hand.Hover)
            {
                hand.Hover = button;
                hand.Dwell = 0f;
                hand.Pressed = false;
                if (button != null) GameAudio.Sfx("ui_move", 0.3f);
            }
            if (button == null) return;
            _lastActivity = Time.unscaledTime;
            float still = Mathf.Max(1.6f * _unit, 300f);   // HUD pixels a second: ~1.6 torso lengths
            if (hand.Speed < still) hand.Dwell += dt;
            if (!hand.Pressed && hand.Dwell >= DwellTime(button))
            {
                hand.Pressed = true;
                Debug.Log($"[Dress] {(hand == _left ? "Left" : "Right")} hand presses {button.Kind} {button.Index} at {hand.Position}");
                Press(button);
            }
        }

        /// <summary>Seconds to hold: items and categories quickly, the buttons that change the whole look or the screen longer.</summary>
        float DwellTime(Button b) => b.Kind == Kind.Surprise || b.Kind == Kind.Remove ? bigDwellSeconds * 1.3f : b.Big ? bigDwellSeconds : dwellSeconds;

        float Progress01(Hand hand, Button b) =>
            hand.Hover != b || hand.Pressed ? 0f : Mathf.Clamp01(hand.Dwell / DwellTime(b));

        // ---------------------------------------------------------------- layout

        /// <summary>
        /// The bubbles sit at fixed places around the player's shoulders, measured in torso lengths, so every child
        /// reaches them the same way (columns 1.36 out from the middle, from 0.86 above the shoulders to 0.96 below;
        /// the top row 1.14 above, 0.84 either side). They follow the player's framing smoothly and hold still while a
        /// hand is pressing one.
        /// </summary>
        void Layout(Body body, float dt)
        {
            if (_layoutDirty || _laidOutFor != CurrentMode)
            {
                _layoutDirty = false;
                _laidOutFor = CurrentMode;
                _buttons.Clear();
                if (CurrentMode == Mode.Mirror || CurrentMode == Mode.ShowDressing)
                {
                    for (int k = 0; k < DressCatalog.SlotCount; k++)
                        _buttons.Add(new Button { Kind = Kind.Slot, Index = k, Offset = new Vector2(-1.36f, 0.86f - k * 0.303f) });
                    for (int k = 0; k <= 6; k++)
                        _buttons.Add(new Button { Kind = Kind.Item, Index = k - 1, Offset = new Vector2(1.36f, 0.86f - k * 0.303f) });
                    var row = CurrentMode == Mode.Mirror
                        ? new[] { Kind.Magic, Kind.Surprise, Kind.Show, Kind.Photo, Kind.Remove }
                        : new[] { Kind.Magic, Kind.Surprise, Kind.Ready, Kind.Photo, Kind.Remove };
                    for (int k = 0; k < row.Length; k++)
                        _buttons.Add(new Button
                        {
                            Kind = row[k], Offset = new Vector2((k - 2) * 0.42f, 1.14f), Size = 0.92f,
                            Big = row[k] == Kind.Show || row[k] == Kind.Photo || row[k] == Kind.Remove || row[k] == Kind.Ready,
                        });
                }
                else if (CurrentMode == Mode.ShowResults)
                {
                    _buttons.Add(new Button { Kind = Kind.Again, Offset = new Vector2(-0.62f, 1.1f), Size = 1.1f, Big = true });
                    _buttons.Add(new Button { Kind = Kind.Leave, Offset = new Vector2(0.62f, 1.1f), Size = 1.1f, Big = true });
                }
                _focus = Mathf.Clamp(_focus, 0, Mathf.Max(0, _buttons.Count - 1));
            }

            // where the framing put the shoulders on the screen and how long a torso is there: the bubbles stay put
            // while the picture does (UpdateFraming), so a hand reaching for one finds it where it was
            Vector2 anchor = ShoulderPx;
            float unit = UnitPx;
            if (_framed && _crop.height > 0f)
            {
                anchor = ToGui(_refShoulder);
                unit = _refUnit / _crop.height * 1080f;
            }
            _anchor = anchor;
            _unit = unit;
            // never bigger than fits: a player close to the camera (the framing can't zoom out further) made the columns
            // run off the top of the screen. Everything stays on the screen, the layout's shape intact.
            float u = Mathf.Clamp(_unit, 220f, 400f);
            float r = 0.142f * u;
            float top = 0f, bottom = 0f;
            foreach (var b in _buttons)
            {
                bool column = b.Kind == Kind.Slot || b.Kind == Kind.Item;
                top = Mathf.Max(top, b.Offset.y * u + r * b.Size + (b.Kind == Kind.Item ? 70f : 0f));   // the category's name above the items
                bottom = Mathf.Max(bottom, -b.Offset.y * u + r * b.Size + (column ? 10f : 36f));        // labels under the action bubbles
            }
            float minY = top + 12f, maxY = 1080f - bottom - 70f;
            float ay = minY <= maxY ? Mathf.Clamp(_anchor.y, minY, maxY) : (minY + maxY) * 0.5f;
            float edge = 1.36f * u + r + 8f;
            Vector2 a = new Vector2(Mathf.Clamp(_anchor.x, edge, Mathf.Max(edge, _guiWidth - edge)), ay);
            foreach (var b in _buttons)
            {
                b.Radius = r * b.Size;
                b.Center = new Vector2(a.x + b.Offset.x * u, a.y - b.Offset.y * u);
            }
        }

        // ---------------------------------------------------------------- actions

        public void Press(Button b)
        {
            _lastActivity = Time.unscaledTime;
            OnPressed(b);
            _introUntil = Mathf.Min(_introUntil, Time.unscaledTime + 1.5f);
            switch (b.Kind)
            {
                case Kind.Slot: SelectCategory((Slot)b.Index); break;
                case Kind.Item: Wear(Category, b.Index); break;
                case Kind.Magic: NextMagic(); break;
                case Kind.Surprise: SurpriseMe(); break;
                case Kind.Show: StartShow(); break;
                case Kind.Ready: StartWalk(); break;
                case Kind.Photo: StartPhoto(); break;
                case Kind.Remove:
                    if (CanUndo) Undo();
                    else RemoveAll();
                    break;
                case Kind.Again: StartShow(); break;
                case Kind.Leave: SetMode(Mode.Mirror); break;
            }
        }

        public void SelectCategory(Slot slot)
        {
            if (slot == Category) return;
            Category = slot;
            _categoryAt = Time.unscaledTime;
            GameAudio.Sfx("paint_pick", 0.8f, 0.9f + 0.05f * (int)slot);
            Debug.Log($"[Dress] Category {slot}");
        }

        /// <summary>Puts on item <paramref name="index"/> of the slot (-1 = take it off); the worn one again = next colour.</summary>
        public void Wear(Slot slot, int index)
        {
            var change = Look.Wear(slot, index, Progress.Finishes);
            int s = (int)slot;
            switch (change)
            {
                case DressLook.Change.Wore:
                    _flash[s] = 1f;
                    _pop[s] = 0f;
                    _poofPending[s] = true;
                    GameAudio.Sfx("dress_poof", 0.9f, 1f + 0.04f * s);
                    ShowToast(DressStrings.ItemName(Look.Worn(slot)));
                    break;
                case DressLook.Change.Recolored:
                    _flash[s] = 0.7f;
                    _poofPending[s] = true;
                    GameAudio.Sfx("dress_color", 0.9f, 0.9f + 0.06f * (Look.Shade[s] % 6));
                    var finish = Look.FinishOf(slot);
                    ShowToast(finish != Finish.Plain ? DressStrings.FinishName(finish) + "!" : DressStrings.NewColor(DressStrings.ItemName(Look.Worn(slot))));
                    break;
                case DressLook.Change.Removed:
                    GameAudio.Sfx("dress_remove", 0.8f);
                    ShowToast(DressStrings.Nothing);
                    break;
                default:
                    return;
            }
            _saveLook = true;
            Debug.Log($"[Dress] {change} {slot}: {Look.Worn(slot)?.Id ?? "-"} colour {Look.ColorOf(slot)} {Look.FinishOf(slot)}");
        }

        public void NextMagic()
        {
            var e = Look.NextEffect();
            GameAudio.Sfx(e == Effect.None ? "dress_remove" : "dress_magic", 0.9f, 0.9f + 0.05f * (int)e);
            ShowToast(DressStrings.MagicOn(DressStrings.EffectName(e)));
            _saveLook = true;
            Debug.Log($"[Dress] Magic {e}");
        }

        public void SurpriseMe()
        {
            KeepForUndo();
            var theme = Look.Surprise(_rng, CurrentMode == Mode.ShowDressing ? ShowTheme : (Theme?)null, Progress.Finishes);
            for (int s = 0; s < DressCatalog.SlotCount; s++)
            {
                if (!Look.IsWorn((Slot)s)) continue;
                _flash[s] = 1f;
                _pop[s] = -RiseAt[s] * 1.1f / 0.38f;   // as the transformation's light rises past it
                _poofPending[s] = true;
            }
            GameAudio.Sfx("dress_surprise");
            Transformation();
            ShowToast(DressStrings.SurpriseLook(DressStrings.ThemeName(theme)));
            _saveLook = true;
            Debug.Log($"[Dress] Surprise ({theme}): {Look.Save()}");
        }

        /// <summary>How far up the body each slot's piece sits (0 the feet, 1 the head): the transformation's light reaches
        /// it then (Top, Bottom, Hair, Head, Face, Back, Hand).</summary>
        static readonly float[] RiseAt = { 0.5f, 0.2f, 0.78f, 0.92f, 0.84f, 0.58f, 0.4f };

        public void RemoveAll()
        {
            KeepForUndo();
            Look.Clear();
            GameAudio.Sfx("dress_remove");
            ShowToast(DressStrings.AllRemoved);
            _saveLook = true;
        }

        /// <summary>For a few seconds after a surprise or "remove all" the remove bubble brings the look back: an arm
        /// raised to admire the outfit may rest on those bubbles, and the look was lost.</summary>
        public bool CanUndo => _undoLook != null && Time.unscaledTime < _undoUntil;

        string _undoLook;
        float _undoUntil;

        void KeepForUndo()
        {
            _undoLook = Look.Save();
            _undoUntil = Time.unscaledTime + 6f;
        }

        public void Undo()
        {
            if (!CanUndo) return;
            Look.CopyFrom(DressLook.Load(_undoLook, Progress.Finishes));
            _undoLook = null;
            for (int s = 0; s < DressCatalog.SlotCount; s++)
            {
                if (!Look.IsWorn((Slot)s)) continue;
                _flash[s] = 1f;
                _pop[s] = -0.04f * s;
                _poofPending[s] = true;
            }
            GameAudio.Sfx("dress_surprise", 0.8f, 0.9f);
            ShowToast(DressStrings.LookBack);
            _saveLook = true;
            Debug.Log($"[Dress] Undo: {Look.Save()}");
        }

        public void SwapHands()
        {
            RightHandHolds = !RightHandHolds;
            _outfit.RightHandHolds = RightHandHolds;
            PlayerPrefs.SetInt(HandKey, RightHandHolds ? 1 : 0);
            PlayerPrefs.Save();
            GameAudio.Sfx("paint_pick");
        }

        void ShowToast(string text)
        {
            _toast = text;
            _toastUntil = Time.unscaledTime + 2.2f;
        }

        // ---------------------------------------------------------------- the photo

        public void StartPhoto()
        {
            if (_countdown >= 0f) return;
            _countdown = 3f;
            GameAudio.Sfx("count", 0.9f, 1f, 0f);
        }

        /// <summary>
        /// The camera picture with the outfit and its sparkles (not the buttons), as a PNG on the box only. The picture
        /// is shown as a polaroid for a few seconds (players only saw a line of text before), and the PNG is encoded on
        /// another thread (on the box's cores the encode stalled the game for a moment).
        /// </summary>
        public void TakePhoto()
        {
            const int w = 1920, h = 1080;
            // drawn twice the size and halved: smooth edges on every GPU (a multisampled texture logs an error on the box's)
            var big = RenderTexture.GetTemporary(w * 2, h * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            big.filterMode = FilterMode.Bilinear;
            var old = cam.targetTexture;
            cam.targetTexture = big;
            cam.Render();
            cam.targetTexture = old;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(big, rt);
            RenderTexture.ReleaseTemporary(big);
            if (_photoPreview == null)
            {
                _photoPreview = new RenderTexture(640, 360, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Photo preview" };
                _photoPreview.Create();
            }
            Graphics.Blit(rt, _photoPreview);
            // a portrait crop round the player (the framing keeps them in the middle): the results' magazine cover
            if (_coverPhoto == null)
            {
                _coverPhoto = new RenderTexture(608, 810, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Cover photo" };
                _coverPhoto.Create();
            }
            float coverW = 0.75f * h / w;
            Graphics.Blit(rt, _coverPhoto, new Vector2(coverW, 1f), new Vector2(0.5f - coverW * 0.5f, 0f));
            _photoShownAt = Time.unscaledTime;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(rt);
            byte[] raw = tex.GetRawTextureData();
            var format = tex.graphicsFormat;
            Destroy(tex);
            string path = Path.Combine(PhotoDir, $"tundu-vishu-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
            string dir = PhotoDir;
            int keep = keepPhotos;
            LastPhoto = path;
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    byte[] png = ImageConversion.EncodeArrayToPNG(raw, format, (uint)w, (uint)h);
                    Directory.CreateDirectory(dir);
                    File.WriteAllBytes(path, png);
                    var all = Directory.GetFiles(dir, "*.png").OrderBy(f => File.GetLastWriteTimeUtc(f)).ToList();
                    for (int i = 0; i < all.Count - keep; i++) File.Delete(all[i]);
                    _photoCount = Math.Min(all.Count, keep);
                    Debug.Log($"[Dress] Photo saved: {path}");
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Dress] Photo not saved: {e.Message}");
                }
            });
            _photoCount = Math.Min(_photoCount + 1, keepPhotos);
            GameAudio.Sfx("paint_photo", vary: 0f);
            _flashScreen = 1f;
        }

        RenderTexture _photoPreview;
        float _photoShownAt = -99f;
        const float PhotoShowSeconds = 3.4f;

        // ---------------------------------------------------------------- the fashion show

        public void StartShow()
        {
            var themes = Enumerable.Range(0, DressCatalog.ThemeCount).Select(t => (Theme)t).Where(t => t != _lastTheme).ToList();
            ShowTheme = themes[_rng.Next(themes.Count)];
            _lastTheme = ShowTheme;
            SetMode(Mode.ShowIntro);
            GameAudio.Sfx("dress_show", vary: 0f);
            GameAudio.Sfx("dress_drumroll", 0.7f, 1f, 0f);
            Debug.Log($"[Dress] Show: theme {ShowTheme}");
        }

        /// <summary>The runway: <paramref name="poses"/> in this order (tests), or a few random ones.</summary>
        public void StartWalk(params ShowPose[] poses)
        {
            var all = Enum.GetValues(typeof(ShowPose)).Cast<ShowPose>().OrderBy(_ => _rng.Next()).ToArray();
            Poses = poses != null && poses.Length > 0 ? poses : all.Take(Mathf.Clamp(posesPerShow, 1, all.Length)).ToArray();
            PoseScores = new float[Poses.Length];
            PoseIndex = 0;
            _runwayPhoto = false;
            NewPose();
            SetMode(Mode.ShowWalk);
            GameAudio.PlayMusic("runway", 0.6f);
            GameAudio.Sfx("dress_curtain", vary: 0f);
            Debug.Log($"[Dress] Runway: {string.Join(", ", Poses)}");
        }

        void NewPose()
        {
            _poseHeld = 0f;
            _poseBest = 0f;
            _poseDone = false;
            _poseDoneAt = -1f;
            _modeTime = 0f;
        }

        void SetMode(Mode mode)
        {
            CurrentMode = mode;
            _modeTime = 0f;
            _layoutDirty = true;
            if (mode != Mode.ShowJudges) _judges?.Hide();
            if (mode == Mode.Mirror || mode == Mode.ShowIntro || mode == Mode.ShowDressing) GameAudio.PlayMusic("dress", 0.8f);
        }

        void UpdateMode(Body body, float dt)
        {
            if (_countdown >= 0f)
            {
                float before = _countdown;
                _countdown -= dt;
                if (Mathf.Ceil(before) != Mathf.Ceil(_countdown) && _countdown > 0f) GameAudio.Sfx("count", 0.9f, 1f, 0f);
                if (_countdown <= 0f)
                {
                    _countdown = -1f;
                    TakePhoto();
                }
            }
            switch (CurrentMode)
            {
                case Mode.ShowIntro:
                {
                    // the roulette of theme cards: a tick as each passes, a fanfare as it lands on the theme
                    int before = Mathf.FloorToInt(RouletteAt(_modeTime - dt)), now = Mathf.FloorToInt(RouletteAt(_modeTime));
                    if (now != before && _modeTime < RouletteLands) GameAudio.Sfx("ui_move", 0.55f, 0.9f + 0.4f * Mathf.Clamp01(_modeTime / RouletteLands), 0f);
                    if (Crossed(RouletteLands, dt))
                    {
                        GameAudio.Sfx("dress_reveal", 1f, 1f, 0f);
                        _flashScreen = 0.45f;
                    }
                    if (_modeTime > IntroSeconds) SetMode(Mode.ShowDressing);
                    break;
                }
                case Mode.ShowDressing:
                {
                    float left = dressSeconds - _modeTime;
                    if (left <= 10f && Mathf.Floor(left) != Mathf.Floor(left + dt) && left > 0f) GameAudio.Sfx("dress_tick", 0.6f, 1f, 0f);
                    if (left <= 0f) StartWalk();
                    break;
                }
                case Mode.ShowWalk:
                    UpdateWalk(body, dt);
                    break;
                case Mode.ShowJudges:
                {
                    // each judge in turn: thinks (a drumroll), raises the paddle (their voice), the stars count up on it
                    for (int j = 0; j < Verdicts.Length; j++)
                    {
                        float think = JudgeStart + j * JudgeGap, score = think + JudgeThink;
                        if (Crossed(think, dt))
                        {
                            _judges?.Think(j);
                            GameAudio.Sfx("dress_drumroll", 0.55f, 1f + 0.05f * j, 0f);
                        }
                        if (Crossed(score, dt))
                        {
                            _judges?.Score(j, Verdicts[j].Stars);
                            GameAudio.Sfx(j == 0 ? "dress_mimi" : j == 1 ? "dress_lumi" : "dress_dino", 0.9f, 1f, 0f);
                            GameAudio.Sfx("dress_paddle", 0.8f, 1f, 0f);
                        }
                        for (int s = 1; s <= Verdicts[j].Stars; s++)
                            if (Crossed(score + 0.25f + s * StarGap, dt)) GameAudio.Sfx("dress_star", 0.8f, 0.85f + 0.08f * s, 0f);
                    }
                    if (_modeTime > JudgeStart + Verdicts.Length * JudgeGap + 1.5f)
                    {
                        if (HeldPart == "judges") StartJudges();   // PerfLab: the judges again, nothing saved
                        else ShowResults();
                    }
                    break;
                }
                case Mode.ShowResults:
                    if (_modeTime > 20f && Time.unscaledTime - _lastActivity > 12f) SetMode(Mode.Mirror);
                    break;
            }
        }

        void UpdateWalk(Body body, float dt)
        {
            if (_modeTime < 1.2f) return;   // the curtains open
            var pose = Poses[PoseIndex];
            float score = _doll ? 0f : PoseCheck.Score(pose, _pose.J, _pose.T);
            if (!_poseDone)
            {
                _poseBest = Mathf.Max(_poseBest, score);
                _poseHeld = score >= PoseCheck.Pass ? _poseHeld + dt : Mathf.Max(0f, _poseHeld - dt * 2f);
                bool held = _poseHeld >= poseHold;
                bool timeUp = _modeTime > 1.2f + poseSeconds;
                if (held || timeUp || RemoteInput.Confirm)
                {
                    _poseDone = true;
                    _poseDoneAt = _modeTime;
                    bool counted = held || RemoteInput.Confirm;
                    PoseScores[PoseIndex] = counted ? Mathf.Max(0.75f, _poseBest) : _poseBest * 0.6f;
                    if (counted)
                    {
                        GameAudio.Sfx("dress_pose", vary: 0f);
                        GameAudio.Sfx("dress_cheer", 0.8f, 1f, 0f);
                        _fx.Burst(_pose.HipC * 0.5f + _pose.ShoulderC * 0.5f, 1.2f);
                        _flashScreen = 0.6f;
                        Flash(9);
                        if (!_runwayPhoto)
                        {
                            _runwayPhoto = true;
                            TakePhoto();
                        }
                    }
                    else GameAudio.Sfx("ui_back", 0.7f);
                    Debug.Log($"[Dress] Pose {pose}: {(counted ? "held" : "missed")}, best {_poseBest:0.00}");
                }
            }
            else if (_modeTime - _poseDoneAt > 1.4f)
            {
                PoseIndex++;
                if (PoseIndex >= Poses.Length)
                {
                    if (HeldPart == "walk") StartWalk();   // PerfLab: the runway again, nothing saved
                    else StartJudges();
                }
                else
                {
                    NewPose();
                    _modeTime = 1.2f;
                }
            }
        }

        /// <summary>PerfLab's <c>show=walk|judges</c>: that part of the show held on the screen for measuring on the box. It
        /// loops and never reaches the results, so no stars, fabrics or photos are saved (a pose isn't counted without
        /// someone holding it).</summary>
        static string HeldPart => PerfSwitches.Get("show");

        void HoldShowPart()
        {
            string part = HeldPart;
            if (part == "walk" && CurrentMode != Mode.ShowWalk)
            {
                ShowTheme = Theme.Princess;
                StartWalk();
            }
            else if (part == "judges" && CurrentMode != Mode.ShowJudges)
            {
                ShowTheme = Theme.Princess;
                PoseScores = new[] { 0.8f, 0.8f, 0.8f };
                StartJudges();
            }
        }

        /// <summary>Whether the show's clock passed <paramref name="at"/> seconds this frame.</summary>
        bool Crossed(float at, float dt) => _modeTime >= at && _modeTime - dt < at;

        /// <summary>The judges' timing (seconds into their part of the show).</summary>
        const float JudgeStart = 0.9f, JudgeThink = 1.1f, JudgeGap = 2.5f, StarGap = 0.16f;

        /// <summary>Current pose's score (0..1) and how long it has been held (for the meter).</summary>
        public float PoseMeter => Mathf.Clamp01(_poseHeld / Mathf.Max(0.01f, poseHold));

        void StartJudges()
        {
            float poses = PoseScores.Length > 0 ? PoseScores.Average() : 0f;
            Verdicts = ShowJudge.Judge(Look, ShowTheme, poses);
            ShowStars = ShowJudge.Total(Verdicts);
            SetMode(Mode.ShowJudges);
            _judges?.Show(_guiWidth);
            Debug.Log($"[Dress] Judges ({ShowTheme}, poses {poses:0.00}): {string.Join(", ", Verdicts.Select(v => $"{v.Judge} {v.Stars} {v.Remark}"))} = {ShowStars}");
        }

        void ShowResults()
        {
            _unlocked = Progress.AddShow(ShowStars);
            PlayerPrefs.SetString(ProgressKey, Progress.Save());
            PlayerPrefs.Save();
            SetMode(Mode.ShowResults);
            GameAudio.Jingle("jingle_cover");
            _fx.Confetti(_guiWidth, 140);
            _lastActivity = Time.unscaledTime;
            Debug.Log($"[Dress] Results: {ShowStars} stars, total {Progress.Stars}, unlocked {string.Join(", ", _unlocked)}");
        }

        // ---------------------------------------------------------------- keys and remote

        void HandleKeys()
        {
            var kb = Keyboard.current;
            bool interactive = CurrentMode == Mode.Mirror || CurrentMode == Mode.ShowDressing || CurrentMode == Mode.ShowResults;
            if (kb != null && interactive)
            {
                for (int i = 0; i < DressCatalog.SlotCount; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame) SelectCategory((Slot)i);
                if (kb.fKey.wasPressedThisFrame) StartPhoto();
                if (kb.rKey.wasPressedThisFrame) SurpriseMe();
                if (kb.eKey.wasPressedThisFrame) NextMagic();
                if (kb.xKey.wasPressedThisFrame) RemoveAll();
                if (kb.zKey.wasPressedThisFrame) Undo();
                if (kb.hKey.wasPressedThisFrame) SwapHands();
                if (kb.sKey.wasPressedThisFrame)
                {
                    if (CurrentMode == Mode.ShowDressing) StartWalk();
                    else StartShow();
                }
            }
            if (!interactive || _buttons.Count == 0) return;
            Vector2 dir = RemoteInput.Left ? Vector2.left : RemoteInput.Right ? Vector2.right : RemoteInput.Up ? Vector2.down : RemoteInput.Down ? Vector2.up : Vector2.zero;
            if (dir != Vector2.zero)
            {
                if (!_remoteFocus) _remoteFocus = true;
                else MoveFocus(dir);
                GameAudio.Sfx("ui_move", 0.4f);
                _lastActivity = Time.unscaledTime;
            }
            if (RemoteInput.Confirm)
            {
                _remoteFocus = true;
                Press(_buttons[Mathf.Clamp(_focus, 0, _buttons.Count - 1)]);
            }
        }

        /// <summary>The remote's arrows: to the nearest bubble in that direction (GUI y grows downward).</summary>
        void MoveFocus(Vector2 dir)
        {
            var from = _buttons[Mathf.Clamp(_focus, 0, _buttons.Count - 1)].Center;
            int best = -1;
            float bestCost = float.MaxValue;
            for (int i = 0; i < _buttons.Count; i++)
            {
                Vector2 d = _buttons[i].Center - from;
                float along = Vector2.Dot(d, dir);
                if (along < 8f) continue;
                float cost = along + Mathf.Abs(dir.x != 0f ? d.y : d.x) * 2.5f;
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = i;
                }
            }
            if (best >= 0) _focus = best;
        }

        // ---------------------------------------------------------------- animation

        void Animate(float dt)
        {
            for (int s = 0; s < DressCatalog.SlotCount; s++)
            {
                _flash[s] = _pop[s] < 0f ? 1f : Mathf.Max(0f, _flash[s] - dt * 2.2f);   // a piece waiting to pop in flashes as it does
                _pop[s] = Mathf.Min(1f, _pop[s] + dt / 0.38f);
            }
            _flashScreen = Mathf.Max(0f, _flashScreen - dt * 2.5f);
            AnimateHud(dt);
        }

        // ---------------------------------------------------------------- scene objects

        Transform MakeQuad(string name, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var mesh = new Mesh { name = name };
            // a coarse grid: the room's darker edges are worked out at its corners
            const int X = 24, Y = 14;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int y = 0; y <= Y; y++)
                for (int x = 0; x <= X; x++)
                {
                    var uv = new Vector2(x / (float)X, y / (float)Y);
                    uvs.Add(uv);
                    verts.Add(new Vector3(uv.x - 0.5f, uv.y - 0.5f));
                    if (x == X || y == Y) continue;
                    int i = y * (X + 1) + x;
                    tris.AddRange(new[] { i, i + X + 1, i + 1, i + 1, i + X + 1, i + X + 2 });
                }
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }
    }
}
