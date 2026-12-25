using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Paint
{
    /// <summary>
    /// "Pikturo!": paint on the TV with your hands. Reworked on 2026-11-10 so that a child can draw without being taught, again on 2026-12-24 (the user:
    /// "great hand tracking, all features working correctly and better graphics, matching the aesthetics of" Vishu! and Vrapo!, and a character).
    ///
    /// <b>Ways to paint</b> (<see cref="PaintWay"/>, OK held on the remote goes on to the next, remembered). <i>Brush strokes</i>, the default: raise a hand and
    /// draw; each movement settles into a clean line or shape. <i>Free</i>: the paint goes exactly where the hand goes. Both also with <i>two hands</i>: one
    /// paints while the other is raised. The rules are in <see cref="PaintPen"/>.
    ///
    /// <b>The paper is within reach.</b> A hand's place on the paper is its place around the body, the same number of pixels per torso length both ways
    /// (<see cref="paperScale"/>): a circle in the air is a circle on the paper, its edges are an easy reach away, and the tools (left), the paints (right)
    /// and the buttons (top) are just beyond them. In camera mode the same layout hangs on the player's picture.
    ///
    /// <b>The brush</b> (<see cref="Hand.Track"/>): shown as quickly as the camera allows, a little ahead of its last picture; the line behind it is its own trail,
    /// and what the stroke settles into is made of the camera's samples themselves (2026-12-24, measured on the user's own drawing with
    /// tools/motion/paint_bench: 50 ms sooner on the screen than before, and nearer to the way the hand really went).
    ///
    /// <b>Colouring pages colour themselves in.</b> On a page the brush and the rainbow stay inside the lines (<see cref="PageRegions"/>), an area that is mostly
    /// coloured fills up, the bucket fills the area a hand rests on, and when every area is done the picture is finished. Each sheet keeps its painting.
    ///
    /// <b>Camera mode</b>: the camera picture is the paper, so children can paint a crown or a moustache on themselves. The picture is framed on the player, so
    /// the hands line up with their image; while nobody paints the framing follows the player, and the painting moves with it.
    ///
    /// The room, the character and the photos on its wall are in PaintGame.Room.cs, the screen in PaintGameHud.cs.
    /// </summary>
    public sealed partial class PaintGame : MonoBehaviour
    {
        public enum Mode { Paper, Camera }

        enum ButtonKind { Tool, Color, Undo, Clear, Page, Size, Symmetry, Mode, Photo, Hand }

        sealed class Button
        {
            public ButtonKind Kind;
            public int Index;
            public Rect Rect;
            /// <summary>Seconds a hand must rest on it.</summary>
            public float Hold;
            /// <summary>Keeps pressing while held (cycle buttons, undo).</summary>
            public bool Repeat;
        }

        sealed class Hand
        {
            public readonly PaintPen Pen = new PaintPen();
            public BrushStroke Stroke;
            public Joint Shoulder, Elbow, Wrist;
            public Color Tint;
            public int Owner;
            /// <summary>
            /// The brush shown. Brush strokes: right at the newest sample, gliding on (the look-ahead of Boks!'s gloves is not for a brush: 10 ms sooner for twice as
            /// many sudden steps). Free, where the paint goes exactly where the brush goes: the brush the user chose on 2026-10-19, a camera frame behind on a
            /// parabola through the last quarter second. Positions are HUD pixels divided by the frame's scale (torso lengths), so the filters mean the same on
            /// the paper and on the camera picture. On the user's drawing (tools/motion/paint_bench): 80-90 ms behind the hand, the free one 120-130.
            /// </summary>
            public HandInterpolator Track => Free ? _exact : _quick;
            public bool Free
            {
                get => _free;
                set
                {
                    _free = value;
                    Rope.Radius = value ? 6f : 3f;
                }
            }
            bool _free;
            readonly HandInterpolator _quick = new HandInterpolator(1.2f, 3f, 3f) { Margin = 0f, MaxExtrapolation = 0.06f };
            readonly HandInterpolator _exact = new HandInterpolator(2f, 1.4f, 2f) { Margin = 1f, FitWindow = 0.25f };
            /// <summary>The camera's samples since the last frame (HUD px, local time, is the camera AI sure): brush strokes are made of them.</summary>
            public readonly List<(Vector2 at, float time, bool sure)> Fresh = new List<(Vector2, float, bool)>();
            /// <summary>Between the cursor and what it paints or points at: 3 px of string, 6 for the free way (1080 px tall screen).</summary>
            public readonly CursorRope Rope = new CursorRope(3f);
            /// <summary>Seen by the camera, through single unsure frames.</summary>
            public readonly HandPresence Presence = new HandPresence();
            /// <summary>Local time of the last sample the camera AI was sure of (<see cref="sureVisibility"/>).</summary>
            public double LastSureAt = double.NegativeInfinity;
            /// <summary>Where this hand's cursor is this frame (HUD pixels), how fast it moves (HUD pixels a second,
            /// y down), and whether it is shown.</summary>
            public Vector2 Cursor, Velocity;
            public bool HasCursor, CursorVisible;
            public Button Hover;
            public float Dwell;
            /// <summary>How far the pointer shown is drawn to the middle of the button it rests on (0..1).</summary>
            public float Pull;
            public bool Pressed;
            /// <summary>While painting: the cursor's speeds, oldest first (finds the arm-drop at the end of a stroke).</summary>
            public readonly List<PenTrace> History = new List<PenTrace>();
            /// <summary>The easy way: the brush left the paper a moment ago. Was it leaving (wipe its tail) or will it be
            /// right back (the same stroke)? Decided when we know.</summary>
            public bool TailPending, TailDown;
            public float TailAt;
            /// <summary>The bucket: the area under the hand, how long it has rested there, the last area it filled.</summary>
            public int FillUnder = -1, FillDone = -1;
            public float FillLinger;
            /// <summary>Brush strokes: this hand's strokes (cut at rests), the line shown while one is drawn (HUD px) and
            /// its ribbons.</summary>
            public readonly StrokeRecorder Recorder = new StrokeRecorder();
            /// <summary>...and the way the brush shown went meanwhile: the line one sees while drawing (it ends where the brush is; the samples run a little
            /// ahead of it).</summary>
            public readonly StrokeRecorder Trail = new StrokeRecorder { PauseSeconds = float.PositiveInfinity };
            public readonly List<Vector2> LivePath = new List<Vector2>();
            public readonly List<Layer> Live = new List<Layer>();
            /// <summary>The brush went down and the hand rested there: a dab, if it goes away without drawing.</summary>
            public bool DotPending;
            public Vector2 DotAt;
        }

        /// <summary>One ribbon of a stroke being drawn or settling (the neon has two, symmetry doubles them).</summary>
        sealed class Layer
        {
            public readonly RibbonMesh Mesh = new RibbonMesh("Paint stroke");
            public PaintRibbon.Style Style;
            public int Pass;
            public bool Mirrored, Inside;
            /// <summary>Its path as last built (canvas px, points at most a third of a width apart) and the colouring
            /// page's area at each point.</summary>
            public readonly List<Vector2> Path = new List<Vector2>();
            public readonly List<int> Areas = new List<int>();
        }

        /// <summary>A finished stroke turning from the line as it was drawn into the line it settled as, then painted in
        /// (canvas pixels).</summary>
        sealed class Settling
        {
            public readonly List<Vector2> From = new List<Vector2>(), To = new List<Vector2>(), Now = new List<Vector2>();
            public readonly List<Layer> Layers = new List<Layer>();
            public float Start, Duration, Seconds;
            public StrokeKind Kind;
            public BrushSettings Brush;
        }

        /// <summary>A little sparkle along a stroke that just settled (HUD px).</summary>
        struct Glint
        {
            public Vector2 At;
            public float Start, Size;
            public Color Color;
        }

        struct Pop
        {
            public Vector2 At;
            public float Start;
            public Color Color;
        }

        [Header("Scene")]
        [SerializeField] Camera cam;
        [SerializeField, Tooltip("Tundu/Fx: paper colour or the camera picture.")] Material backgroundMaterial;
        [SerializeField, Tooltip("Tundu/Fx, premultiplied (One, OneMinusSrcAlpha): the painting.")] Material canvasMaterial;
        [SerializeField, Tooltip("Tundu/Fx, alpha blended: colouring page lines.")] Material lineArtMaterial;
        [SerializeField, Tooltip("Tundu/Brush: stamps into the painting.")] Material brushMaterial;
        [SerializeField, Tooltip("Tundu/PaintStroke with tools/paint/art.py's paint_strokes.png: brush strokes into the painting.")]
        Material strokeMaterial;
        [Header("The room (art/paint) and the screen (tools/paint/hud_art.py)")]
        [SerializeField, Tooltip("The HUD's pictures, their rectangles, and the strokes of the game's name.")] Texture2D uiSheet;
        [SerializeField] TextAsset uiJson;
        [SerializeField, Tooltip("The room with the easel, wider than 16:9; the paper lies on its board.")] Texture2D roomTexture;
        [SerializeField, Tooltip("The living paintbrush (art/paint/pal.blend).")] GameObject palModel;
        [SerializeField, Tooltip("Tundu/PaintPal.")] Material palMaterial;
        [SerializeField, Tooltip("Hidden/Tundu/MirrorPrep (Vishu!'s): the camera picture's grain and light.")] Material cameraCleanMaterial;
        [SerializeField, Tooltip("Hidden/Tundu/PaintCamera: brightened, its colours put right.")] Material cameraGradeMaterial;

        [Header("The paper (HUD pixels of a 1080 px tall screen)")]
        [SerializeField, Tooltip("HUD pixels per torso length: a hand's place on the paper is its place around the body. " +
                                 "Bigger = less arm movement, more of the camera's wobble.")]
        float paperScale = 480f;
        [SerializeField, Tooltip("Where the player's shoulders sit on the screen. The paper reaches from 0.87 torso lengths " +
                                 "above them (over the head) to 0.78 below (above the navel: hands resting at the belly " +
                                 "or on the hips are under the paper, they don't paint).")]
        float paperShoulderY = 578f;
        [SerializeField] int paperWidth = 1056;
        [SerializeField] int paperHeight = 792;
        [SerializeField] Color paperColor = new Color(1f, 0.973f, 0.933f);
        [SerializeField, Tooltip("The dark sheet (neon, glitter and white look best on it).")]
        Color darkPaperColor = new Color(0.03f, 0.035f, 0.085f);

        [Header("The camera picture")]
        [SerializeField] int cameraCanvasWidth = 1280;
        [SerializeField] int cameraCanvasHeight = 720;
        [SerializeField, Tooltip("The picture shows from this far below the hips (torso lengths)...")]
        float frameBelowHips = 0.75f;
        [SerializeField, Tooltip("...to this far above the shoulders (room for a crown).")]
        float frameAboveShoulders = 1.15f;

        [Header("Hands")]
        [SerializeField, Tooltip("Seconds a hand must rest on a colour or a brush to pick it.")]
        float quickHoldSeconds = 0.4f;
        [SerializeField, Tooltip("...on undo, pages, size.")]
        float holdSeconds = 0.6f;
        [SerializeField, Tooltip("...on buttons that change a lot (clear, camera, photo).")]
        float bigHoldSeconds = 1f;
        [SerializeField, Tooltip("Cycle buttons (stamps, pages, undo) press again after this much longer.")]
        float repeatSeconds = 1f;
        [SerializeField, Tooltip("A button's time only runs while the hand is slower than this (torso lengths a second).")]
        float holdStillSpeed = 1.6f;
        [SerializeField, Tooltip("An arm within this many degrees of hanging straight down is resting (brush up).")]
        float restAngle = 35f;
        [SerializeField, Tooltip("A wrist sample this visible or more is one the camera AI is sure of (it caps the visibility " +
                                 "by its own trust in the spot, and holds back the samples it doubts). Only sure moments put " +
                                 "the brush down or count toward a rest.")]
        float sureVisibility = 0.6f;
        [SerializeField, Tooltip("...and the hand counts as sure until this long after the last such sample (seconds).")]
        float sureWithin = 0.12f;
        [SerializeField, Tooltip("While a hand paints it is kept this long without a usable sample (seconds; else 0.3): a " +
                                 "few unsure frames in the middle of a circle no longer end the stroke.")]
        float paintingGrace = 0.6f;

        [Header("The end of a stroke")]
        [SerializeField, Tooltip("When the brush lifts because the hand left, the fast movement just before (torso lengths " +
                                 "a second) was the arm leaving, not painting: its wet paint is wiped.")]
        float leavingSpeed = 2f;
        [SerializeField, Tooltip("The easy way: ...and so was the movement down, at this speed or faster, before the arm came to rest.")]
        float droppingSpeed = 0.5f;
        [SerializeField, Tooltip("The easy way: off the paper for this long (or on a button) = it left. Sooner back = the same stroke.")]
        float leftAfterSeconds = 0.35f;
        [SerializeField, Tooltip("Paint stays wet (can still be wiped) this long.")]
        float wetSeconds = 0.5f;
        [SerializeField, Tooltip("...the easy way: longer, a child's arm sinks slowly.")]
        float easyWetSeconds = 1.2f;

        [Header("Brush strokes")]
        [SerializeField, Tooltip("A finished stroke turns into its clean line over this long (seconds)...")]
        float settleSeconds = 0.2f;
        [SerializeField, Tooltip("...and into an exact shape (a line, a circle, a polygon...) over this long.")]
        float snapSeconds = 0.32f;

        [Header("Two hands: the other hand is the switch")]
        [SerializeField, Tooltip("The switch turns on when the free hand's wrist is this high above the hips " +
                                 "(torso lengths: 0 = hips, 1 = shoulders): lifted to the chest.")]
        float switchOn = 0.6f;
        [SerializeField, Tooltip("...and off below this height. Well below the elbow's height (0.36): the camera sometimes " +
                                 "pulls a wrist held in front of the chest down onto its elbow for a few frames.")]
        float switchOff = 0.2f;

        [Header("Colouring pages")]
        [SerializeField, Tooltip("The bucket fills the area a hand has rested on for this long.")]
        float fillRestSeconds = 0.35f;
        [SerializeField, Tooltip("A brush may stray this far past a line (torso lengths) and still colour the area it was in: " +
                                 "a hand in the air wobbles by 0.03-0.05, a scribble overshoots more.")]
        float lineSlack = 0.12f;

        [Header("Photos")]
        [SerializeField, Tooltip("Newest photos kept on the box (older ones are deleted).")]
        int keepPhotos = 60;

        public static readonly Color[] Palette =
        {
            Hex("#FF5A4E"), Hex("#FF9F1C"), Hex("#FFC93C"), Hex("#9BE15D"), Hex("#2FA84F"), Hex("#31C6F4"),
            Hex("#2F6BFF"), Hex("#7B61FF"), Hex("#FF7EC8"), Hex("#8B5A2B"), Hex("#1E1E24"), Hex("#FFFFFF"),
        };
        /// <summary>Brush diameters in HUD pixels at 480 px per torso length (they scale with the frame).</summary>
        static readonly float[] Sizes = { 18f, 36f, 64f };
        static readonly string[] SizeNames = { "S", "M", "L" };
        static readonly BrushShape[] StampShapes = { BrushShape.Star, BrushShape.Heart, BrushShape.Flower, BrushShape.Footprint, BrushShape.Bubble };
        const int ToolCount = 8;
        const float ReferenceScale = 480f;
        /// <summary>The paper's top edge, torso lengths above the shoulders (it is 1.65 tall).</summary>
        const float PaperAbove = 0.87f;
        /// <summary>The middle of the tools and of the paints, torso lengths below the shoulders (the tools a little higher: the character stands under them).</summary>
        const float ToolsMiddle = -0.17f, ColorsMiddle = -0.02f;
        /// <summary>OK held this long on the remote changes the way to paint.</summary>
        const float WayHoldSeconds = 1f;

        public Mode CurrentMode { get; private set; } = Mode.Paper;
        /// <summary>How the brush goes down and what it paints (<see cref="PaintWay"/>). Remembered on the box.</summary>
        public PaintWay Way { get; private set; } = PaintWay.Strokes;
        /// <summary>Each stroke settles clean (brush strokes), else the paint goes exactly where the hand went (free).</summary>
        public bool Shaped => Way == PaintWay.Strokes || Way == PaintWay.StrokesTwoHands;
        /// <summary>One hand paints while the other is raised (two hands), else either hand paints once it is raised.</summary>
        public bool Switched => Way == PaintWay.TwoHands || Way == PaintWay.StrokesTwoHands;
        public int ColorIndex { get; private set; }
        public PaintTool Tool { get; private set; } = PaintTool.Marker;
        public int SizeIndex { get; private set; } = 1;
        public bool Mirror { get; private set; }
        public BrushShape StampShape { get; private set; } = BrushShape.Star;
        /// <summary>Colouring page shown, -1 = a blank sheet.</summary>
        public int PageIndex => _sheet >= 1 && _sheet <= PageCount ? _sheet - 1 : -1;
        /// <summary>The dark blank sheet (after the pages).</summary>
        public bool DarkPaper => _sheet == PageCount + 1;
        public int PageCount => _pages?.Length ?? 0;
        public PaintCanvas Canvas => CurrentMode == Mode.Camera ? _cameraCanvas : _paperCanvas;
        /// <summary>The colouring page's areas (null on a blank sheet and in camera mode).</summary>
        public PageRegions Regions => Canvas?.Regions;
        public PaintPen LeftPen => _left.Pen;
        public PaintPen RightPen => _right.Pen;
        /// <summary>Two hands: which hand paints (the other one is the switch). Remembered on the box.</summary>
        public bool RightHanded { get; private set; } = true;
        /// <summary>Two hands: the free hand is raised, the brush paints.</summary>
        public bool SwitchOn { get; private set; }
        /// <summary>Strokes since the game opened (the hints go away after a few): brush strokes count as they settle.</summary>
        public int StrokeCount { get; private set; }
        /// <summary>Brush strokes: what each stroke settled as, oldest first (the last 200; for the tests and the log).</summary>
        public readonly List<StrokeKind> SettledKinds = new List<StrokeKind>();
        /// <summary>Colouring pages finished since the game opened.</summary>
        public int PicturesFinished { get; private set; }
        /// <summary>Where the paper is on the screen (HUD pixels of a 1080 px tall screen); in camera mode the whole screen.</summary>
        public Rect PaperRect => _paper;
        /// <summary>Camera mode: the part of the camera picture on screen, in view space (Body coordinates).</summary>
        public Rect CameraCrop => _crop;
        public CameraFeed Feed => _feed;
        /// <summary>The newest photo's file (written on another thread: <see cref="PhotoSaving"/> until it's there).</summary>
        public string LastPhoto { get; private set; }
        public bool PhotoSaving => _photoTask != null && !_photoTask.IsCompleted;

        PaintCanvas _paperCanvas, _cameraCanvas;
        PaintCameraLook _cameraLook;
        Material _bg, _canvasMat, _lineMat, _brush, _stroke;
        Mesh _quad;
        Transform _bgQuad, _canvasQuad, _lineQuad;
        Texture2D[] _pages;
        Task<PageRegions>[] _pageRegions;
        RenderTexture[] _parked;
        int _sheet;
        bool _celebrated;
        BodyHands _bodyHands;
        CameraFeed _feed;
        readonly Hand _left = new Hand { Owner = 0, Stroke = new BrushStroke(11, 0), Shoulder = Joint.LeftShoulder, Elbow = Joint.LeftElbow, Wrist = Joint.LeftWrist };
        readonly Hand _right = new Hand { Owner = 1, Stroke = new BrushStroke(17, 1), Shoulder = Joint.RightShoulder, Elbow = Joint.RightElbow, Wrist = Joint.RightWrist };
        Hand[] _hands;
        readonly List<Button> _buttons = new List<Button>();
        readonly List<Pop> _pops = new List<Pop>();
        Rect _paper, _toolBar, _colorBar, _topBar;
        float _guiWidth = 1920f;
        // the frame: where the player's shoulders are on the screen and how many HUD pixels a torso length is
        Vector2 _frameHud;
        float _scale = ReferenceScale, _unit;
        float _laidX, _laidY, _laidScale = -1f;
        Mode _laidMode;
        PaintWay _laidWay;
        Rect _crop;
        Vector2 _frameCentre;
        bool _cropValid, _framedSomeone;
        float _cropUnit, _cropAspect;
        bool _framed;
        string _toast;
        float _toastUntil, _flash, _stampSoundAt, _celebrateUntil, _lastPaintAt;
        Color _flashColor = Color.white;
        AudioSource _brushLoop;
        float _brushLevel;
        MotionDebugOverlay _mirror;
        bool _mirrorWasVisible;
        Task _photoTask;
        double _lastBodySample;
        // (the way is remembered under a new key since brush strokes became the default: a box that had the easy way
        // because it was the default gets brush strokes)
        const string RightHandedKey = "paint.rightHanded", WayKey = "paint.way2";

        Hand BrushHand => RightHanded ? _right : _left;
        Hand FreeHand => RightHanded ? _left : _right;
        Hand Other(Hand hand) => hand == _left ? _right : _left;

        string PhotoDir => Path.Combine(Application.persistentDataPath, "Photos");

        /// <summary>Canvas pixels per HUD pixel.</summary>
        float CanvasPerHud => CurrentMode == Mode.Paper ? Canvas.Width / Mathf.Max(1f, _paper.width) : Canvas.Width / Mathf.Max(1f, _guiWidth);
        /// <summary>The brush's diameter on the screen (HUD pixels): the same share of the player's reach in both modes.</summary>
        float BrushHudSize => Sizes[SizeIndex] * _scale / ReferenceScale;

        BrushSettings Settings => new BrushSettings
        {
            Tool = Tool, Color = Palette[ColorIndex], Size = BrushHudSize * CanvasPerHud, StampShape = StampShape, Mirror = Mirror,
            Regions = Canvas.Regions, LineSlack = lineSlack * _scale * CanvasPerHud,
        };

        // ---------------------------------------------------------------- lifecycle

        static readonly string[] Sounds =
        {
            "paint_down", "paint_settle", "paint_snap", "paint_stamp", "paint_pick", "paint_fill", "paint_undo", "paint_clear", "paint_photo", "ui_move", "ui_select",
        };
        readonly List<ResourceRequest> _sounds = new List<ResourceRequest>();

        void Start()
        {
            useGUILayout = false;   // OnGUI uses no GUILayout: no layout event before every repaint
            foreach (string sound in Sounds) _sounds.Add(Resources.LoadAsync<AudioClip>("Sfx/" + sound));   // (loaded when first played, they held the first strokes up)
            _hands = new[] { _right, _left };
            _bodyHands = BodyHands.Instance != null ? BodyHands.Instance : FindAnyObjectByType<BodyHands>();
            // The skeleton mirror lives on the app-wide motion rig: not here (the brushes and the character show that one is seen), given back to the next scene.
            _mirror = MotionSystem.Instance != null ? MotionSystem.Instance.GetComponent<MotionDebugOverlay>() : null;
            if (_mirror != null)
            {
                _mirrorWasVisible = _mirror.Visible;
                _mirror.Visible = false;
            }

            _bg = new Material(backgroundMaterial);
            _canvasMat = new Material(canvasMaterial);
            _lineMat = new Material(lineArtMaterial);
            _brush = new Material(brushMaterial);
            if (strokeMaterial != null) _stroke = new Material(strokeMaterial);
            _quad = MakeQuadMesh();
            _bgQuad = CreateQuad("Background", _bg, 0);
            _canvasQuad = CreateQuad("Painting", _canvasMat, 1);
            _lineQuad = CreateQuad("Colouring page", _lineMat, 2);

            _paperCanvas = new PaintCanvas(paperWidth, paperHeight, _brush);
            _pages = Resources.LoadAll<Texture2D>("Paint/Pages").OrderBy(t => t.name).ToArray();
            _parked = new RenderTexture[_pages.Length + 2];
            FindPageRegions();
            _left.Tint = Brand.Current.PlayerColor(1);
            _right.Tint = Brand.Current.PlayerColor(0);
            RightHanded = PlayerPrefs.GetInt(RightHandedKey, 1) == 1;
            Way = (PaintWay)Mathf.Clamp(PlayerPrefs.GetInt(WayKey, (int)PaintWay.Strokes), 0, 3);

            _brushLoop = gameObject.AddComponent<AudioSource>();
            _brushLoop.clip = Resources.Load<AudioClip>("Sfx/paint_brush");
            _brushLoop.loop = true;
            _brushLoop.volume = 0f;
            if (_brushLoop.clip != null) _brushLoop.Play();

            _guiWidth = Screen.width / (Screen.height / GameHud.Height);
            _frameHud = new Vector2(_guiWidth * 0.5f, paperShoulderY);
            _scale = paperScale;
            StartRoom();
            ApplyWay();
            ApplyMode();
            Layout();
            GameAudio.PlayMusic("paint");
            Debug.Log($"[Paint] Ready: {_pages.Length} colouring pages, paper {paperWidth}x{paperHeight}, {Way}");
        }

        void OnDestroy()
        {
            if (_feed != null) CameraFeed.Release();
            _feed = null;
            if (_mirror != null)
            {
                _mirror.Visible = _mirrorWasVisible;
            }
            _paperCanvas?.Dispose();
            _cameraCanvas?.Dispose();
            _cameraLook?.Dispose();
            if (_parked != null)
                foreach (var rt in _parked)
                    if (rt != null)
                    {
                        rt.Release();
                        Destroy(rt);
                    }
            foreach (var m in new[] { _bg, _canvasMat, _lineMat, _brush, _stroke })
                if (m != null) Destroy(m);
            EndRoom();
            _hud?.Dispose();
            foreach (var layer in _spareLayers) layer.Mesh.Destroy();
            foreach (var hand in new[] { _left, _right })
                foreach (var layer in hand.Live) layer.Mesh.Destroy();
            foreach (var settling in _settling)
                foreach (var layer in settling.Layers) layer.Mesh.Destroy();
            if (_quad != null) Destroy(_quad);
        }

        void Update()
        {
            if (GameNavigation.HandleCommonKeys(StrokeCount > 0, counts: false)) return;
            float dt = Time.deltaTime;
            _guiWidth = Screen.width / (Screen.height / GameHud.Height);
            var body = MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null;
            UpdateFrame(body, dt);
            Layout();
            FitQuads();
            HandleKeys();

            bool mouse = _bodyHands != null && _bodyHands.UsingMouse;
            Canvas.Clock = Time.unscaledTime;
            if (mouse) UpdateMouse(dt);
            else
            {
                if (body == null) SwitchOn = false;
                else if (body.SampleTime != _lastBodySample)
                {
                    _lastBodySample = body.SampleTime;
                    OnBodySample(body);
                }
                foreach (var hand in _hands) UpdateHand(hand, body, dt);
            }
            UpdateStrokes();
            Canvas.Prepare();
            UpdateRoom(body, dt);
            Canvas.Dry();
            Canvas.Flush();
            Canvas.Present();
            _canvasMat.SetTexture("_BaseMap", Canvas.Shown);
            UpdateSound(dt);
            _flash = Mathf.Max(0f, _flash - dt * 2.5f);
        }

        // ---------------------------------------------------------------- the frame: where a hand is on the screen

        /// <summary>
        /// Paper: the player's shoulders are at a fixed spot of the screen and a torso length is <see cref="paperScale"/>
        /// pixels, wherever they stand. Camera: the picture's framing on the player decides both.
        /// </summary>
        void UpdateFrame(Body body, float dt)
        {
            if (CurrentMode == Mode.Camera)
            {
                UpdateCameraPicture(body, dt);
                if (_framedSomeone && _crop.height > 0f && _cropUnit > 0f)
                {
                    _scale = GameHud.Height * _cropUnit / _crop.height;
                    _frameHud = ViewToHud(_frameCentre);
                }
                else   // nobody has stood in the picture yet: the buttons where a player in the middle would reach them
                {
                    _scale = GameHud.Height / (frameBelowHips + 1f + frameAboveShoulders);
                    _frameHud = new Vector2(_guiWidth * 0.5f, frameAboveShoulders * _scale);
                }
                return;
            }
            _scale = paperScale;
            _frameHud = new Vector2(_guiWidth * 0.5f, paperShoulderY);
        }

        /// <summary>Camera mode: a point of the camera picture (view space) on the screen.</summary>
        Vector2 ViewToHud(Vector2 view) =>
            new Vector2((view.x - _crop.xMin) / _crop.width * _guiWidth, (1f - (view.y - _crop.yMin) / _crop.height) * GameHud.Height);

        /// <summary>A hand's point (<see cref="Body.HandPoint"/>: the wrist carried on along the arm from the steady
        /// shoulder, like BodyHands) on the screen, on a track of the body (Raw, Fast). Until 2026-11-17 the wrist was
        /// pushed along the forearm, which brought in the elbow's errors: on the box's recordings the brush jumped a fifth
        /// to a third more (tools/motion/hand_replay.py), with the same reach.</summary>
        Vector2 HandHud(Body body, Hand hand, Vector3[] track)
        {
            Vector2 point = body.HandPoint(track, hand.Shoulder, hand.Wrist);
            if (CurrentMode == Mode.Camera) return ViewToHud(point);
            // (the paper hangs on the smooth body: shoulder jitter would otherwise shake both cursors)
            Vector2 shoulders = body.ShoulderCenter;
            return new Vector2(_frameHud.x + (point.x - shoulders.x) / _unit * _scale, _frameHud.y - (point.y - shoulders.y) / _unit * _scale);
        }

        // ---------------------------------------------------------------- hands

        /// <summary>
        /// A new camera sample: where are the hands, and (two hands) is the switch up? Position and switch go into the
        /// brush's track together, so a stroke follows the switch at exactly the right moments.
        /// </summary>
        void OnBodySample(Body body)
        {
            double now = Time.unscaledTimeAsDouble;
            float torso = body.TorsoLength;
            if (torso >= 0.02f) _unit = _unit <= 0f ? torso : Mathf.Lerp(_unit, torso, 0.1f);
            bool framed = CurrentMode == Mode.Camera ? _crop.height > 0f && _cropUnit > 0f : _unit >= 0.02f;

            bool rightSeen = _right.Presence.Sample(body.Visibility[(int)_right.Wrist], now);
            bool leftSeen = _left.Presence.Sample(body.Visibility[(int)_left.Wrist], now);
            if (rightSeen && body.Visibility[(int)_right.Wrist] >= sureVisibility) _right.LastSureAt = now;
            if (leftSeen && body.Visibility[(int)_left.Wrist] >= sureVisibility) _left.LastSureAt = now;
            if (Switched)
            {
                var free = FreeHand;
                bool freeSeen = free == _left ? leftSeen : rightSeen;
                bool freeOnToolbar = free.CursorVisible && OverBars(free.Cursor);   // it's pressing a button, not switching
                if (freeOnToolbar || !free.Presence.Tracked(now) || body.FastTorsoLength <= 0.02f) SwitchOn = false;
                else if (freeSeen)
                    SwitchOn = PaintPen.SwitchState(SwitchOn, (body.Fast[(int)free.Wrist].y - body.FastHipCenter.y) / body.FastTorsoLength,
                                                    switchOn, switchOff);
                // (else a frame the camera AI is unsure about: the switch stays as it was)
            }
            else SwitchOn = false;
            if (!framed) return;
            if (rightSeen) Take(_right, body, now);
            if (leftSeen) Take(_left, body, now);
        }

        void Take(Hand hand, Body body, double now)
        {
            var at = HandHud(body, hand, body.Raw);
            hand.Track.Sample(body.SampleTime, at / _scale, SwitchOn, now);
            hand.Fresh.Add((at, (float)hand.Track.LocalTime(body.SampleTime), body.Visibility[(int)hand.Wrist] >= sureVisibility));
        }

        void UpdateHand(Hand hand, Body body, float dt)
        {
            double now = Time.unscaledTimeAsDouble;
            double grace = hand.Pen.State == PenState.Painting ? paintingGrace : HandPresence.Grace;
            bool tracked = body != null && hand.Presence.Tracked(now, grace) && hand.Track.HasSample && _scale > 1f;
            bool sure = now - hand.LastSureAt <= sureWithin;
            Vector2 pos = hand.Cursor;
            bool switchAt = false;
            if (!tracked)
            {
                hand.Track.Reset();
                hand.Rope.Reset();
                hand.Velocity = Vector2.zero;
                hand.HasCursor = false;
            }
            else
            {
                pos = hand.Rope.Follow((Vector2)hand.Track.Evaluate(now, dt, out switchAt) * _scale);
                hand.Velocity = hand.HasCursor && dt > 0f
                    ? Vector2.Lerp(hand.Velocity, (pos - hand.Cursor) / dt, 1f - Mathf.Exp(-dt / 0.05f))
                    : Vector2.zero;
                hand.HasCursor = true;
            }
            bool onScreen = tracked && pos.x >= 0f && pos.x <= _guiWidth && pos.y >= 0f && pos.y <= GameHud.Height;
            bool resting = tracked && IsResting(body, hand);
            int change;
            if (!Switched) change = hand.Pen.UpdateEasy(now, onScreen, pos, InsidePaper(pos), resting, _scale, sure);
            else if (hand == BrushHand) change = hand.Pen.UpdateSwitch(tracked, pos, onScreen, InsidePaper(pos) >= 0f, resting, switchAt);
            else change = hand.Pen.UpdatePointer(onScreen && !resting, pos);   // the switch hand points, it never paints
            hand.Cursor = pos;
            hand.CursorVisible = hand.Pen.Visible;
            Dwell(hand, hand.CursorVisible ? ButtonAt(pos, hand.Hover) : null, dt);
            if (Shaped) ApplyStrokes(hand, change, pos, dt, sure);
            else Apply(hand, change, pos, dt);
            hand.Fresh.Clear();
        }

        /// <summary>Development without a camera: the mouse is the brush, its button puts it down.</summary>
        void UpdateMouse(float dt)
        {
            var hand = _right;
            var other = _left;
            if (other.TailPending) SettleTail(other);
            other.CursorVisible = false;
            foreach (var h in _hands) h.Fresh.Clear();
            Dwell(other, null, dt);
            _left.Rope.Reset();    // the camera's cursors start fresh after the mouse
            _right.Rope.Reset();
            var zone = _bodyHands.Right.Position;
            var pos = new Vector2(zone.x * _guiWidth, (1f - zone.y) * GameHud.Height);
            bool onScreen = zone.x >= 0f && zone.x <= 1f && zone.y >= 0f && zone.y <= 1f;
            var mouse = Mouse.current;
            bool held = mouse != null && mouse.leftButton.isPressed;
            hand.Velocity = hand.HasCursor && dt > 0f ? Vector2.Lerp(hand.Velocity, (pos - hand.Cursor) / dt, 0.5f) : Vector2.zero;
            hand.HasCursor = true;
            int change = hand.Pen.UpdateMouse(pos, onScreen, onScreen && InsidePaper(pos) >= 0f, held);
            hand.Cursor = pos;
            hand.CursorVisible = onScreen;
            if (Shaped) ApplyStrokes(hand, change, pos, dt);
            else Apply(hand, change, pos, dt);
            var button = onScreen ? ButtonAt(pos, null) : null;
            if (button != null && mouse != null && mouse.leftButton.wasPressedThisFrame) Press(button);
            hand.Hover = button;
            hand.Dwell = 0f;
        }

        /// <summary>Starts, continues or ends this hand's stroke from the pen's state.</summary>
        void Apply(Hand hand, int change, Vector2 hud, float dt)
        {
            float now = Time.unscaledTime;
            var canvasPos = HudToCanvas(hud);
            bool resumed = false;
            if (hand.TailPending)
            {
                if (change > 0 && hand.Pen.LastArrival == PenArrival.Back)
                {
                    hand.TailPending = false;   // off the edge and right back: the same stroke, nothing to wipe
                    resumed = true;
                }
                else if (change > 0 || now - hand.TailAt > leftAfterSeconds || hand.Hover != null || hand.Pen.State == PenState.Away)
                    SettleTail(hand);           // it left for good (a button, the arm dropped, or it stayed away)
            }

            if (change > 0)
            {
                if (!resumed)
                {
                    if (Other(hand).Pen.State != PenState.Painting) PushUndo();   // both hands painting together = one undo step
                    hand.History.Clear();
                    StrokeCount++;
                }
                if (Tool == PaintTool.Fill)
                {
                    hand.FillUnder = hand.FillDone = -1;
                    hand.FillLinger = 0f;
                    if (!resumed) FillAt(hand, canvasPos);
                }
                else
                {
                    hand.Stroke.Begin(Canvas, Settings, canvasPos);
                    if (!resumed)
                    {
                        GameAudio.Sfx("paint_down", 0.5f);
                        Debug.Log($"[Paint] Stroke starts at {canvasPos} ({Tool}, colour {ColorIndex}, {(hand == _left ? "left" : "right")} hand" +
                                  (Way == PaintWay.Easy ? $", arrived by {hand.Pen.LastArrival})" : ")"));
                    }
                }
            }
            else if (change < 0 && hand.Stroke.Active)
            {
                var why = hand.Pen.LastLift;
                if (why == PenLift.Switch)
                {
                    // a deliberate stop (the switch went down, the mouse button up): the stroke ends as it is
                    hand.Stroke.End(Canvas, Settings);
                    Debug.Log($"[Paint] Stroke ends: {hand.Stroke.Distance:0} px");
                }
                else
                {
                    hand.Stroke.Abort();
                    hand.TailAt = now;
                    hand.TailDown = Way == PaintWay.Easy && (why != PenLift.OffPaper || hud.y > _paper.yMax - 0.05f * _scale);
                    if (Way == PaintWay.Easy && why == PenLift.OffPaper) hand.TailPending = true;   // back in a moment, or gone?
                    else SettleTail(hand);
                }
                Sparkle(hand);
            }

            if (hand.Pen.State != PenState.Painting) return;
            _lastPaintAt = now;
            if (Tool == PaintTool.Fill)
            {
                FillWhereItRests(hand, canvasPos, dt);
                return;
            }
            if (!hand.Stroke.Active) return;
            hand.History.Add(new PenTrace { Time = now, Speed = hand.Velocity.magnitude, Down = hand.Velocity.y });
            if (hand.History.Count > 240) hand.History.RemoveAt(0);
            int stamps = hand.Stroke.StampsPlaced;
            hand.Stroke.MoveTo(Canvas, Settings, canvasPos, dt);
            if (hand.Stroke.StampsPlaced > stamps && now > _stampSoundAt)
            {
                _stampSoundAt = now + 0.12f;
                GameAudio.Sfx("paint_stamp", 0.7f, 1f + 0.08f * (hand.Stroke.StampsPlaced % 5), 0.03f);
            }
            Sparkle(hand);
        }

        /// <summary>
        /// The brush lifted because the hand left (it dropped, went for a button, was lost): that last movement wasn't
        /// painting. Wipes the still-wet paint from where the hand got fast (or, the easy way, started down).
        /// </summary>
        void SettleTail(Hand hand)
        {
            hand.TailPending = false;
            bool down = hand.TailDown || (Way == PaintWay.Easy && hand.Pen.State == PenState.Away);
            float since = PaintPen.LeavingSince(hand.History, hand.TailAt, leavingSpeed * _scale, droppingSpeed * _scale, down);
            int wiped = float.IsPositiveInfinity(since) ? 0 : Canvas.Wipe(hand.Owner, since);
            Debug.Log($"[Paint] Stroke ends: {hand.Stroke.Distance:0} px, tail of {wiped} stamps wiped");
        }

        // ---------------------------------------------------------------- brush strokes

        readonly List<Settling> _settling = new List<Settling>();
        readonly Stack<Settling> _spareSettling = new Stack<Settling>();
        readonly Stack<Layer> _spareLayers = new Stack<Layer>();
        readonly List<Glint> _glints = new List<Glint>();
        readonly ShapedStroke _shaped = new ShapedStroke();
        readonly List<Vector2> _path = new List<Vector2>(1024);
        readonly BrushStroke _dabs = new BrushStroke(23);

        /// <summary>
        /// Brush strokes, one frame of a hand. The brush goes down and lifts as the easy way's does; while it is down the
        /// camera's samples of the hand go into its stroke (the mouse: its place each frame) and the brush shown leaves the line one sees, a rest ends the stroke (it settles) and moving on begins the next one from
        /// there; when the brush lifts, the arm's leaving is taken back (as the easy way wipes its wet paint) and the
        /// stroke settles. The bucket works as it does the easy way.
        /// </summary>
        void ApplyStrokes(Hand hand, int change, Vector2 hud, float dt, bool sure = true)
        {
            float now = Time.unscaledTime;
            var rec = hand.Recorder;
            if (change > 0)
            {
                hand.History.Clear();
                if (Tool == PaintTool.Fill)
                {
                    hand.FillUnder = hand.FillDone = -1;
                    hand.FillLinger = 0f;
                    PushUndo();
                    FillAt(hand, HudToCanvas(hud));
                }
                else
                {
                    rec.Begin(hud, now, _scale);
                    hand.Trail.Begin(hud, now, _scale);
                    hand.DotPending = false;
                    GameAudio.Sfx("paint_down", 0.35f);
                    Debug.Log($"[Paint] Stroke starts at {HudToCanvas(hud)} ({Tool}, colour {ColorIndex}, {(hand == _left ? "left" : "right")} hand, " +
                              (Switched ? "the switch)" : $"arrived by {hand.Pen.LastArrival})"));
                }
            }
            else if (change < 0)
            {
                if (rec.Recording)
                {
                    var why = hand.Pen.LastLift;
                    if (why != PenLift.Switch)   // (a deliberate stop, the mouse's button: the stroke ends as it is)
                    {
                        bool down = why != PenLift.OffPaper || hud.y > _paper.yMax - 0.05f * _scale;
                        float since = PaintPen.LeavingSince(hand.History, now, leavingSpeed * _scale, droppingSpeed * _scale, down);
                        if (!float.IsPositiveInfinity(since))
                        {
                            rec.TrimFrom(since);
                            hand.Trail.TrimFrom(since);
                        }
                    }
                    FinishStroke(hand, lifted: true);
                }
                // raised, held still, lowered without drawing: a dab where it rested (eyes, buttons, dots)
                if (hand.DotPending) SettleDot(hand);
                hand.DotPending = false;
                rec.Clear();
                hand.Trail.Clear();
                hand.LivePath.Clear();
            }
            if (hand.Pen.State != PenState.Painting) return;
            _lastPaintAt = now;
            if (Tool == PaintTool.Fill)
            {
                FillWhereItRests(hand, HudToCanvas(hud), dt);
                return;
            }
            hand.History.Add(new PenTrace { Time = now, Speed = hand.Velocity.magnitude, Down = hand.Velocity.y });
            if (hand.History.Count > 240) hand.History.RemoveAt(0);
            if (UsingMouse) Add(hud, now, sure);
            else foreach (var sample in hand.Fresh) Add(sample.at, sample.time, sample.sure);
            if (rec.Recording) hand.Trail.Add(hud, now, sure);

            void Add(Vector2 at, float time, bool certain)
            {
                switch (rec.Add(at, time, certain))
                {
                    case StrokeEvent.Paused:
                        FinishStroke(hand, lifted: false);
                        hand.Trail.Clear();
                        break;
                    case StrokeEvent.Resumed:
                        hand.History.Clear();
                        hand.Trail.Begin(rec.RestPoint, now, _scale);
                        break;
                }
            }
        }

        bool UsingMouse => _bodyHands != null && _bodyHands.UsingMouse;

        readonly List<Vector2> _evened = new List<Vector2>();

        /// <summary>For tests: a finished stroke's samples, the hand's way made of them, and what it settled as.</summary>
        public static System.Action<StrokeRecorder, IReadOnlyList<Vector2>, ShapedStroke> StrokeDone;

        /// <summary>
        /// A hand's stroke is finished (it rested, or the brush lifted): cleaned up (<see cref="StrokeShaper"/>), and it
        /// starts turning from the line shown into the line it settled as (<see cref="UpdateStrokes"/> paints it in).
        /// </summary>
        void FinishStroke(Hand hand, bool lifted)
        {
            var rec = hand.Recorder;
            float now = Time.unscaledTime;
            if (lifted) rec.End();
            // the arm dropping right after a rest: nothing new was drawn (the drop's slow start is what the leaving rule
            // leaves: on the box the scripted arm's was 73 px; a stroke from a rest that ends by the brush lifting, without
            // a rest at its end, is that drop unless it is long)
            float began = Time.realtimeSinceStartup;
            IReadOnlyList<Vector2> way = UsingMouse ? rec.Points : StrokeShaper.Even(rec.Points, rec.Times, _scale, output: _evened);
            if (rec.FromRest && StrokeShaper.Length(way) < (lifted ? 0.22f : 0.1f) * _scale) return;   // (the samples' own length is mostly their noise)
            StrokeShaper.Shape(way, _scale, _shaped);
            StrokeDone?.Invoke(rec, way, _shaped);
            if (!lifted && rec.JustArrived)   // (a dab at most, not a little stroke)
            {
                _shaped.Kind = StrokeKind.Dot;
                _shaped.Points.Clear();
                _shaped.Points.Add(rec.RestPoint);
            }
            if (_shaped.Kind == StrokeKind.Dot)
            {
                // the hand rested where the brush went down: a dab, if it goes away from there without drawing
                if (!lifted && !rec.FromRest)
                {
                    hand.DotPending = true;
                    hand.DotAt = _shaped.Points[0];
                }
                return;
            }
            hand.DotPending = false;
            hand.Trail.Live(now, hand.LivePath);
            if (hand.LivePath.Count < 2) rec.Live(now, hand.LivePath);   // (a stroke drawn by code has no trail)

            var s = _spareSettling.Count > 0 ? _spareSettling.Pop() : new Settling();
            ToCanvas(hand.LivePath, s.From);
            ToCanvas(_shaped.Points, s.To);
            s.Now.Clear();
            s.Kind = _shaped.Kind;
            s.Brush = Settings;
            s.Start = now;
            s.Seconds = Mathf.Max(0.05f, now - rec.StartTime);
            s.Duration = _shaped.Kind == StrokeKind.Dot ? 0f : _shaped.Snapped ? snapSeconds : settleSeconds;
            Layers(s.Layers, s.Brush, !Ribbons(s.Brush.Tool));
            foreach (var l in s.Layers) l.Style.Closed = _shaped.Closed;   // (round its start: no seam)
            _settling.Add(s);
            hand.LivePath.Clear();
            Counted(_shaped.Kind);

            // a glint here and there along it, a chime (a little more for an exact shape)
            float length = StrokeShaper.Length(_shaped.Points);
            int glints = _shaped.Kind == StrokeKind.Dot ? 1 : Mathf.Clamp(Mathf.RoundToInt(length / (0.32f * _scale)), 2, 9);
            for (int i = 0; i < glints; i++)
            {
                var at = glints == 1 ? _shaped.Points[0] : StrokeShaper.At(_shaped.Points, (i + 0.5f) / glints);
                _glints.Add(new Glint { At = at, Start = now + s.Duration * 0.6f + i * 0.035f, Size = _shaped.Snapped ? 36f : 26f, Color = new Color(1f, 0.84f, 0.3f) });
            }
            if (_glints.Count > 60) _glints.RemoveRange(0, _glints.Count - 60);
            if (_shaped.Snapped)
            {
                GameAudio.Sfx("paint_snap", 0.75f, 1f + 0.06f * (int)_shaped.Kind);
                _pal?.Hop();
                if (_shaped.Closed) _pops.Add(new Pop { At = Centre(_shaped.Points), Start = now + s.Duration * 0.7f, Color = s.Brush.Color });
            }
            else if (_shaped.Kind != StrokeKind.Dot) GameAudio.Sfx("paint_settle", 0.55f, 1f, 0.06f);
            Debug.Log($"[Paint] Stroke settles as {_shaped.Kind}{(_shaped.Corners > 0 ? $" ({_shaped.Corners} corners)" : "")}: " +
                      $"{rec.Points.Count} points, {rec.Length:0} px, {(lifted ? "the brush lifted" : "a rest")}, {(Time.realtimeSinceStartup - began) * 1000f:0.0} ms");
        }

        /// <summary>A dab where the hand rested (raised, held still, lowered without drawing).</summary>
        void SettleDot(Hand hand)
        {
            float now = Time.unscaledTime;
            var s = _spareSettling.Count > 0 ? _spareSettling.Pop() : new Settling();
            s.From.Clear();
            s.To.Clear();
            s.Now.Clear();
            s.To.Add(HudToCanvas(hand.DotAt));
            s.Kind = StrokeKind.Dot;
            s.Brush = Settings;
            s.Start = now;
            s.Seconds = 0.1f;
            s.Duration = 0f;
            foreach (var l in s.Layers) _spareLayers.Push(l);
            s.Layers.Clear();
            _settling.Add(s);
            _glints.Add(new Glint { At = hand.DotAt, Start = now, Size = 28f, Color = new Color(1f, 0.84f, 0.3f) });
            GameAudio.Sfx("paint_stamp", 0.45f, 1.25f);
            Counted(StrokeKind.Dot);
            Debug.Log($"[Paint] A dab at {s.To[0]}");
        }

        void Counted(StrokeKind kind)
        {
            StrokeCount++;
            SettledKinds.Add(kind);
            if (SettledKinds.Count > 200) SettledKinds.RemoveAt(0);
        }

        static Vector2 Centre(List<Vector2> pts)
        {
            Vector2 sum = Vector2.zero;
            int n = pts.Count > 1 && pts[0] == pts[pts.Count - 1] ? pts.Count - 1 : pts.Count;
            for (int i = 0; i < n; i++) sum += pts[i];
            return sum / Mathf.Max(1, n);
        }

        void ToCanvas(List<Vector2> hud, List<Vector2> canvas)
        {
            canvas.Clear();
            foreach (var p in hud) canvas.Add(HudToCanvas(p));
        }

        /// <summary>Does the tool paint ribbons (the others put their stamps along the stroke when it settles)?</summary>
        static bool Ribbons(PaintTool tool) =>
            tool == PaintTool.Marker || tool == PaintTool.Rainbow || tool == PaintTool.Neon || tool == PaintTool.Eraser;

        /// <summary>
        /// The ribbons a stroke of this tool is made of: the brush (gouache), the rainbow (gouache whose hue goes round),
        /// the neon (a soft glow and a bright core), the eraser (a felt tip that erases); the other tools show a thin
        /// guide while drawn and put their stamps along the stroke when it settles. With symmetry each has its mirror.
        /// </summary>
        void Layers(List<Layer> layers, BrushSettings brush, bool live)
        {
            foreach (var l in layers) _spareLayers.Push(l);
            layers.Clear();
            void Add(StrokeTexture texture, float width, Color colour, int pass, bool rainbow = false)
            {
                for (int m = 0; m < (brush.Mirror ? 2 : 1); m++)
                {
                    var l = _spareLayers.Count > 0 ? _spareLayers.Pop() : new Layer();
                    l.Style = new PaintRibbon.Style
                    {
                        Width = Mathf.Max(3f, width), Texture = texture, Color = colour, Rainbow = rainbow, RainbowPeriod = 900f,
                        Linear = QualitySettings.activeColorSpace == ColorSpace.Linear,
                    };
                    l.Pass = pass;
                    l.Mirrored = m == 1;
                    l.Inside = BrushStroke.StaysInside(brush.Tool) && brush.Regions != null;
                    layers.Add(l);
                }
            }
            float size = brush.Size;
            switch (brush.Tool)
            {
                case PaintTool.Marker: Add(StrokeTexture.Paint, size * 1.15f, brush.Color, 0); break;
                case PaintTool.Rainbow: Add(StrokeTexture.Paint, size * 1.15f, Color.white, 0, rainbow: true); break;
                case PaintTool.Neon:
                    Add(StrokeTexture.Soft, size * 3.2f, brush.Color.WithAlpha(0.5f), 0);
                    Add(StrokeTexture.Felt, size * 0.45f, Color.Lerp(brush.Color, Color.white, 0.65f), 0);
                    break;
                case PaintTool.Eraser: Add(StrokeTexture.Felt, size * 2f, Color.white, 1); break;
                default:
                    if (live) Add(StrokeTexture.Felt, size * 0.3f, brush.Color.WithAlpha(0.45f), 0);
                    break;
            }
        }

        /// <summary>A path that stays within <paramref name="size"/>: made a small ring round its middle, which a closed ribbon paints as a round dab.</summary>
        static bool Dab(List<Vector2> path, float size)
        {
            if (path.Count == 0) return false;
            Vector2 lo = path[0], hi = lo;
            foreach (var p in path)
            {
                lo = Vector2.Min(lo, p);
                hi = Vector2.Max(hi, p);
            }
            if ((hi - lo).magnitude > size) return false;
            var c = (lo + hi) * 0.5f;
            path.Clear();
            for (int i = 0; i <= 24; i++) path.Add(c + new Vector2(Mathf.Cos(i * Mathf.PI / 12f), Mathf.Sin(i * Mathf.PI / 12f)) * (size * 0.2f));
            return true;
        }

        /// <summary>
        /// The strokes on the canvas this frame: each hand's stroke being drawn (the line healing behind the hand), each
        /// finished stroke turning into its clean line, and painted in when it has (one undo step each).
        /// </summary>
        void UpdateStrokes()
        {
            float now = Time.unscaledTime;
            var canvas = Canvas;
            if (_stroke != null)
                foreach (var hand in _hands)
                {
                    var rec = hand.Trail;
                    if (!hand.Recorder.Recording || rec.Points.Count < 2)
                    {
                        hand.LivePath.Clear();
                        continue;
                    }
                    rec.Live(now, hand.LivePath);
                    ToCanvas(hand.LivePath, _path);
                    var brush = Settings;
                    Layers(hand.Live, brush, true);
                    // a hand that has hardly moved yet: a round dab of paint, not the knot its shaking makes
                    bool dab = Dab(_path, brush.Size * 1.1f);
                    foreach (var l in hand.Live) l.Style.Closed = dab;
                    Show(hand.Live, _path, brush, Mathf.Max(0.05f, now - rec.StartTime), canvas, live: true);
                }
            for (int i = 0; i < _settling.Count; i++)
            {
                var s = _settling[i];
                float t = s.Duration <= 0f ? 1f : (now - s.Start) / s.Duration;
                if (t < 1f)
                {
                    if (_stroke != null && s.Layers.Count > 0)
                    {
                        float k = 1f - (1f - t) * (1f - t) * (1f - t);
                        StrokeShaper.Blend(s.From, s.To, k, Mathf.Clamp(Mathf.Max(s.From.Count, s.To.Count * 2), 16, 800), s.Now);
                        Show(s.Layers, s.Now, s.Brush, s.Seconds, canvas, live: true);
                    }
                    continue;
                }
                PaintIn(s, canvas);
                foreach (var l in s.Layers) _spareLayers.Push(l);
                s.Layers.Clear();
                _settling.RemoveAt(i--);
                _spareSettling.Push(s);
            }
        }

        /// <summary>Builds a stroke's ribbons along <paramref name="path"/> (canvas px) and shows them over the picture
        /// this frame, or (<paramref name="live"/> false) paints them into it.</summary>
        void Show(List<Layer> layers, List<Vector2> path, in BrushSettings brush, float seconds, PaintCanvas canvas, bool live)
        {
            if (_stroke == null || path.Count < 2) return;
            var page = brush.Regions;
            foreach (var l in layers)
            {
                var p = l.Path;
                Densify(path, Mathf.Max(3f, l.Style.Width * 0.3f), p);
                if (l.Mirrored)
                    for (int i = 0; i < p.Count; i++) p[i] = new Vector2(canvas.Width - p[i].x, p[i].y);
                l.Areas.Clear();
                if (l.Inside && page != null)
                {
                    if (l.Mirrored)
                        foreach (var q in p) l.Areas.Add(page.At(q.x, q.y));   // (the mirror colours whatever area it falls in)
                    else PaintRibbon.Areas(page, p, brush.LineSlack, seconds / Mathf.Max(1, p.Count), l.Areas);
                }
                l.Mesh.Set(p, l.Style, l.Areas.Count > 0 ? l.Areas : null, canvas.Width, canvas.Height);
                if (l.Mesh.Empty) continue;
                if (live) canvas.ShowLive(l.Mesh.Mesh, _stroke, l.Pass);
                else canvas.Commit(l.Mesh.Mesh, _stroke, l.Pass);
            }
        }

        /// <summary>A settled stroke painted into the picture (one undo step): its ribbons, or the tool's stamps along it;
        /// on a colouring page what it coloured counts, and an area that is mostly coloured fills up.</summary>
        void PaintIn(Settling s, PaintCanvas canvas)
        {
            PushUndo();
            var brush = s.Brush;
            if (s.To.Count == 1 || !Ribbons(brush.Tool) || _stroke == null)
            {
                // a dab, or stamps along the stroke (stars, spray, glitter): the brush stroke's own, dry at once
                _dabs.Begin(canvas, brush, s.To[0]);
                for (int i = 1; i < s.To.Count; i++) _dabs.MoveTo(canvas, brush, s.To[i], 0f);
                _dabs.End(canvas, brush);
                foreach (int region in _dabs.Completed) AreaDone(region);
                _dabs.Completed.Clear();
                if (brush.Tool == PaintTool.Stamp) GameAudio.Sfx("paint_stamp", 0.7f, 1.1f);
                return;
            }
            Show(s.Layers, s.To, brush, s.Seconds, canvas, live: false);
            var page = brush.Regions;
            if (page == null) return;
            // what it coloured (the brush and the rainbow stay inside the lines), or what the eraser took away
            float radius = brush.Size * 0.55f;
            foreach (var l in s.Layers)
            {
                if (brush.Tool == PaintTool.Eraser)
                {
                    foreach (var q in l.Path) page.Uncover(q, radius * 2f);
                    continue;
                }
                if (!l.Inside || l.Areas.Count != l.Path.Count) continue;
                _touched.Clear();
                for (int i = 0; i < l.Path.Count; i++)
                {
                    int area = l.Areas[i];
                    if (area <= 0) continue;
                    page.Cover(area, l.Path[i], radius);
                    if (!_touched.Contains(area)) _touched.Add(area);
                }
                foreach (int area in _touched)
                {
                    if (page.Done(area) || !page.ShouldComplete(area)) continue;
                    var fill = brush.Tool == PaintTool.Rainbow ? Color.HSVToRGB(UnityEngine.Random.value, 0.75f, 1f) : brush.Color;
                    canvas.FillRegion(area, fill, behind: true);
                    page.MarkDone(area);
                    AreaDone(area);
                }
            }
        }

        /// <summary>The path with points added along long segments (a line or a polygon's side is two points), its own
        /// points kept (corners stay corners).</summary>
        static void Densify(List<Vector2> path, float step, List<Vector2> output)
        {
            output.Clear();
            for (int i = 0; i < path.Count; i++)
            {
                if (i > 0)
                {
                    Vector2 a = path[i - 1], b = path[i];
                    int extra = Mathf.Min(500, Mathf.FloorToInt(Vector2.Distance(a, b) / step));
                    for (int k = 1; k <= extra; k++) output.Add(Vector2.Lerp(a, b, k / (extra + 1f)));
                }
                output.Add(path[i]);
            }
        }

        readonly List<int> _touched = new List<int>();

        /// <summary>Every stroke finished and painted in at once (before something changes the picture: undo, a sheet,
        /// the mode...).</summary>
        void FlushStrokes()
        {
            if (_hands == null) return;
            foreach (var hand in _hands)
            {
                if (hand.Recorder.Recording) FinishStroke(hand, lifted: true);
                hand.Recorder.Clear();
                hand.Trail.Clear();
                hand.LivePath.Clear();
                hand.DotPending = false;
            }
            var canvas = Canvas;
            foreach (var s in _settling)
            {
                PaintIn(s, canvas);
                foreach (var l in s.Layers) _spareLayers.Push(l);
                s.Layers.Clear();
                _spareSettling.Push(s);
            }
            _settling.Clear();
        }

        /// <summary>Areas of the colouring page a stroke just filled up: a sparkle on each, and is the picture finished?</summary>
        void Sparkle(Hand hand)
        {
            if (hand.Stroke.Completed.Count == 0) return;
            foreach (int region in hand.Stroke.Completed) AreaDone(region);
            hand.Stroke.Completed.Clear();
        }

        void AreaDone(int region)
        {
            var page = Canvas.Regions;
            if (page == null) return;
            _pops.Add(new Pop { At = CanvasToHud(page.Middle(region)), Start = Time.unscaledTime, Color = Palette[ColorIndex] });
            if (_pops.Count > 12) _pops.RemoveAt(0);
            GameAudio.Sfx("paint_fill", 0.9f, 1f + 0.05f * (page.CountedDone % 6));
            Debug.Log($"[Paint] Area {region} is done ({page.CountedDone} of {page.CountedTotal})");
            if (_celebrated || !page.Finished) return;
            _celebrated = true;
            PicturesFinished++;
            _celebrateUntil = Time.unscaledTime + CelebrateSeconds;
            GameAudio.Jingle("jingle_win");
            _pal?.Cheer(CelebrateSeconds);
            Debug.Log($"[Paint] Picture {PageIndex} is finished");
        }

        /// <summary>The bucket where the brush went down: the page's area under it (at once, no read-back), or on a blank
        /// sheet whatever is closed in by paint.</summary>
        void FillAt(Hand hand, Vector2 canvasPos)
        {
            var page = Canvas.Regions;
            int filled;
            if (page != null)
            {
                int region = page.At(canvasPos.x, canvasPos.y);
                Canvas.FillRegion(region, Palette[ColorIndex], behind: false);
                bool wasDone = page.Done(region);
                page.MarkDone(region);
                hand.FillDone = region;
                filled = page.Area(region);
                if (!wasDone) AreaDone(region);
            }
            else filled = Canvas.Fill(canvasPos, Palette[ColorIndex]);
            GameAudio.Sfx(filled > 0 ? "paint_fill" : "ui_back", filled > 0 ? 1f : 0.4f);
            Debug.Log($"[Paint] Fill at {canvasPos} with colour {ColorIndex}: {filled} pixels");
        }

        /// <summary>The bucket while the brush stays down on a colouring page: every area the hand rests on fills.</summary>
        void FillWhereItRests(Hand hand, Vector2 canvasPos, float dt)
        {
            var page = Canvas.Regions;
            if (page == null) return;
            int under = page.At(canvasPos.x, canvasPos.y);
            if (under != hand.FillUnder)
            {
                hand.FillUnder = under;
                hand.FillLinger = 0f;
                return;
            }
            hand.FillLinger += dt;
            if (hand.FillLinger < fillRestSeconds || under == hand.FillDone) return;
            PushUndo();
            FillAt(hand, canvasPos);
        }

        /// <summary>The bucket at a point of the sheet (canvas pixels, row 0 at the bottom), as one undo step.</summary>
        public void BucketAt(Vector2 canvasPoint)
        {
            LiftAll();
            PushUndo();
            FillAt(_right, canvasPoint);
        }

        /// <summary>Ends every stroke as it is and dries the paint (before a toolbar action changes the picture).</summary>
        void LiftAll()
        {
            if (_hands == null) return;
            FlushStrokes();
            foreach (var hand in _hands)
            {
                if (hand.TailPending) SettleTail(hand);
                hand.Pen.Lift();
                if (hand.Stroke.Active) hand.Stroke.End(Canvas, Settings);
                Sparkle(hand);
            }
            Canvas.DryAll();
            Canvas.Flush();
            _canvasMat.SetTexture("_BaseMap", Canvas.Shown);
        }

        void PushUndo()
        {
            _touchedSheet = true;
            Canvas.PushUndo();
            var page = Canvas.Regions;
            if (page == null) return;
            ref var slot = ref _pageUndo[_pageUndoHead];
            slot = page.Save(slot);
            _pageUndoHead = (_pageUndoHead + 1) % PaintCanvas.MaxUndo;
            _pageUndoCount = Mathf.Min(_pageUndoCount + 1, PaintCanvas.MaxUndo);
        }

        // what was coloured on the page at each undo step (kept in step with the canvas's own undo pictures)
        readonly PageRegions.Snapshot[] _pageUndo = new PageRegions.Snapshot[PaintCanvas.MaxUndo];
        int _pageUndoHead, _pageUndoCount;

        /// <summary>Holding a hand on a button presses it (a ring fills). The time only runs while the hand is nearly
        /// still: a hand on its way somewhere passes over buttons.</summary>
        void Dwell(Hand hand, Button button, float dt)
        {
            if (button != hand.Hover)
            {
                hand.Hover = button;
                hand.Dwell = 0f;
                hand.Pressed = false;
                if (button != null) GameAudio.Sfx("ui_move", 0.35f);
            }
            hand.Pull = Mathf.MoveTowards(hand.Pull, button != null ? 1f : 0f, dt / 0.12f);
            if (button == null) return;
            if (hand.Velocity.magnitude < holdStillSpeed * _scale) hand.Dwell += dt;
            if (!hand.Pressed && hand.Dwell >= button.Hold)
            {
                hand.Pressed = true;
                Press(button);
            }
            else if (hand.Pressed && button.Repeat && hand.Dwell >= button.Hold + repeatSeconds)
            {
                hand.Dwell = button.Hold;
                Press(button);
            }
        }

        float DwellProgress(Hand hand) => hand.Hover == null || hand.Pressed ? 0f : Mathf.Clamp01(hand.Dwell / hand.Hover.Hold);

        /// <summary>
        /// Arm hanging straight down at the side = resting, the brush lifts. An arm reaching forward and down (painting
        /// low, toward the TV) also points down in the picture, but it looks short there. (World depth would tell
        /// "in front of the body" too, but MediaPipe's wrist depth is too noisy for a hanging arm.)
        /// </summary>
        bool IsResting(Body body, Hand hand)
        {
            if (body == null || !body.IsVisible(hand.Elbow, 0.3f)) return false;
            Vector2 shoulder = body.Fast[(int)hand.Shoulder], elbow = body.Fast[(int)hand.Elbow], wrist = body.Fast[(int)hand.Wrist];
            if (Vector2.Angle(elbow - shoulder, Vector2.down) >= restAngle || Vector2.Angle(wrist - elbow, Vector2.down) >= restAngle)
                return false;
            return Vector2.Distance(shoulder, wrist) >= 0.85f * body.FastTorsoLength;   // shorter = foreshortened, reaching forward
        }

        /// <summary>How far inside the paper a point is (HUD pixels; negative = off it, or over a toolbar).</summary>
        float InsidePaper(Vector2 p)
        {
            float inside = Mathf.Min(Mathf.Min(p.x - _paper.xMin, _paper.xMax - p.x), Mathf.Min(p.y - _paper.yMin, _paper.yMax - p.y));
            if (CurrentMode != Mode.Camera) return inside;
            inside = Mathf.Min(inside, Outside(_toolBar, p));
            inside = Mathf.Min(inside, Outside(_colorBar, p));
            return Mathf.Min(inside, Outside(_topBar, p));
        }

        /// <summary>The distance from a rectangle: positive outside it, negative inside.</summary>
        static float Outside(Rect r, Vector2 p)
        {
            float dx = Mathf.Max(r.xMin - p.x, p.x - r.xMax), dy = Mathf.Max(r.yMin - p.y, p.y - r.yMax);
            if (dx <= 0f && dy <= 0f) return Mathf.Max(dx, dy);
            return new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude;
        }

        bool OverBars(Vector2 p) => _toolBar.Contains(p) || _colorBar.Contains(p) || _topBar.Contains(p);

        Vector2 HudToCanvas(Vector2 hud)
        {
            var c = Canvas;
            if (CurrentMode == Mode.Paper)
                return new Vector2((hud.x - _paper.x) / _paper.width * c.Width, (1f - (hud.y - _paper.y) / _paper.height) * c.Height);
            return new Vector2(hud.x / _guiWidth * c.Width, (1f - hud.y / GameHud.Height) * c.Height);
        }

        Vector2 CanvasToHud(Vector2 canvas)
        {
            var c = Canvas;
            if (CurrentMode == Mode.Paper)
                return new Vector2(_paper.x + canvas.x / c.Width * _paper.width, _paper.y + (1f - canvas.y / c.Height) * _paper.height);
            return new Vector2(canvas.x / c.Width * _guiWidth, (1f - canvas.y / c.Height) * GameHud.Height);
        }

        /// <summary>The button under a point: a little bigger than it looks, and bigger still for the one the hand is
        /// already on (it doesn't slip off with the hand's small wobbles).</summary>
        Button ButtonAt(Vector2 hud, Button current)
        {
            if (Celebrating) return null;   // (they're off the screen)
            if (current != null && _buttons.Contains(current) && Grow(current.Rect, 0.045f * _scale).Contains(hud)) return current;
            Button best = null;
            float bestD = float.MaxValue;
            foreach (var b in _buttons)
            {
                if (!Grow(b.Rect, 0.012f * _scale).Contains(hud)) continue;
                float d = Vector2.Distance(hud, b.Rect.center);
                if (d < bestD)
                {
                    bestD = d;
                    best = b;
                }
            }
            return best;
        }

        static Rect Grow(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + 2f * by, r.height + 2f * by);

        // ---------------------------------------------------------------- actions

        void Press(Button b)
        {
            switch (b.Kind)
            {
                case ButtonKind.Tool: SelectTool((PaintTool)b.Index); break;
                case ButtonKind.Color: SelectColor(b.Index); break;
                case ButtonKind.Undo: Undo(); break;
                case ButtonKind.Size: NextSize(); break;
                case ButtonKind.Symmetry: ToggleSymmetry(); break;
                case ButtonKind.Page: NextPage(); break;
                case ButtonKind.Hand: SwapHands(); break;
                case ButtonKind.Clear: Clear(); break;
                case ButtonKind.Mode: SetMode(CurrentMode == Mode.Paper ? Mode.Camera : Mode.Paper); break;
                case ButtonKind.Photo: SavePhoto(); break;
            }
        }

        /// <summary>Brush strokes or free, either hand raised or two hands (one paints while the other is raised).</summary>
        public void SetWay(PaintWay way)
        {
            if (way == Way) return;
            LiftAll();
            Way = way;
            PlayerPrefs.SetInt(WayKey, (int)way);
            PlayerPrefs.Save();
            ApplyWay();
            GameAudio.Sfx("ui_select", vary: 0f);
            StrokeCount = 0;   // (the character shows how this way works until the first stroke)
            ShowToast(PaintStrings.WayChanged(way));
            Debug.Log($"[Paint] Way: {way}");
        }

        void ApplyWay()
        {
            SwitchOn = false;
            foreach (var hand in new[] { _left, _right }) hand.Free = !Shaped;
            float wet = Switched ? wetSeconds : easyWetSeconds;
            if (_paperCanvas != null) _paperCanvas.WetSeconds = wet;
            if (_cameraCanvas != null) _cameraCanvas.WetSeconds = wet;
            ResetHandTracks();
            _laidScale = -1f;   // (two hands has one more button)
        }

        /// <summary>Two hands, left-handed players: the left hand paints and the right hand is the switch (and back).</summary>
        public void SwapHands()
        {
            LiftAll();
            RightHanded = !RightHanded;
            PlayerPrefs.SetInt(RightHandedKey, RightHanded ? 1 : 0);
            PlayerPrefs.Save();
            SwitchOn = false;
            ResetHandTracks();
            GameAudio.Sfx("paint_pick", 1f, RightHanded ? 1.1f : 0.9f);
            ShowToast(PaintStrings.HandSwapped(RightHanded));
            Debug.Log($"[Paint] {(RightHanded ? "Right" : "Left")} hand paints");
        }

        public void SelectTool(PaintTool tool)
        {
            if (tool == PaintTool.Stamp && Tool == PaintTool.Stamp)   // pressing Stamps again: the next stamp
                StampShape = StampShapes[(Array.IndexOf(StampShapes, StampShape) + 1) % StampShapes.Length];
            Tool = tool;
            GameAudio.Sfx("paint_pick");
            Debug.Log($"[Paint] Tool {Tool}{(Tool == PaintTool.Stamp ? " " + StampShape : "")}");
        }

        public void SelectColor(int index)
        {
            ColorIndex = Mathf.Clamp(index, 0, Palette.Length - 1);
            if (Tool == PaintTool.Eraser) Tool = PaintTool.Marker;   // picking a colour means "paint with it"
            GameAudio.Sfx("paint_pick", 1f, 0.85f + 0.04f * ColorIndex);
            _pal?.Dip();
            Debug.Log($"[Paint] Colour {ColorIndex}");
        }

        public void NextSize()
        {
            SizeIndex = (SizeIndex + 1) % Sizes.Length;
            GameAudio.Sfx("paint_pick", 1f, 0.9f + 0.15f * SizeIndex);
        }

        public void ToggleSymmetry()
        {
            Mirror = !Mirror;
            GameAudio.Sfx("paint_pick", 1f, Mirror ? 1.2f : 0.9f);
        }

        public void Undo()
        {
            LiftAll();
            if (!Canvas.Undo())
            {
                ShowToast(PaintStrings.NothingToUndo);
                return;
            }
            var page = Canvas.Regions;
            if (page != null && _pageUndoCount > 0)
            {
                _pageUndoHead = (_pageUndoHead + PaintCanvas.MaxUndo - 1) % PaintCanvas.MaxUndo;
                _pageUndoCount--;
                page.Restore(_pageUndo[_pageUndoHead]);
                if (!page.Finished) _celebrated = false;
            }
            GameAudio.Sfx("paint_undo");
        }

        public void Clear()
        {
            LiftAll();
            PushUndo();
            Canvas.Clear();
            Canvas.Regions?.Clear();
            _celebrated = false;
            GameAudio.Sfx("paint_clear");
            _flash = 0.6f;
            _flashColor = CurrentMode == Mode.Paper ? (DarkPaper ? darkPaperColor : paperColor) : Color.white;
            _touchedSheet = false;
        }

        /// <summary>The next sheet: blank, each colouring page, the dark sheet, and round again. Every sheet keeps its
        /// painting while the others are shown.</summary>
        public void NextPage()
        {
            if (CurrentMode != Mode.Paper) return;
            SetSheet((_sheet + 1) % (PageCount + 2));
            GameAudio.Sfx("paint_clear", 0.6f, 1.2f);
        }

        /// <summary>Shows a colouring page (0..PageCount-1), or with -1 the blank sheet.</summary>
        public void ShowPage(int page)
        {
            if (CurrentMode != Mode.Paper) return;
            SetSheet(page >= 0 && page < PageCount ? page + 1 : 0);
        }

        void SetSheet(int sheet)
        {
            if (sheet == _sheet) return;
            LiftAll();
            // put the sheet's painting away (each sheet keeps its own), take out the next one's
            ref var parked = ref _parked[_sheet];
            if (parked == null)
            {
                parked = new RenderTexture(_paperCanvas.Texture.descriptor) { name = $"Paint sheet {_sheet}" };
                parked.Create();
            }
            Graphics.CopyTexture(_paperCanvas.Texture, parked);
            _sheet = sheet;
            _paperCanvas.Clear();
            if (_parked[sheet] != null) Graphics.CopyTexture(_parked[sheet], _paperCanvas.Texture);
            _paperCanvas.ForgetUndo();   // undo doesn't reach back onto another sheet
            _pageUndoCount = 0;
            int page = PageIndex;
            _paperCanvas.SetRegions(page >= 0 ? RegionsOf(page) : null);
            _celebrated = _paperCanvas.Regions != null && _paperCanvas.Regions.Finished;
            ApplyMode();
            Debug.Log($"[Paint] Sheet {(page >= 0 ? _pages[page].name : DarkPaper ? "dark" : "blank")}" +
                      (Regions != null ? $": {Regions.Count} areas, {Regions.CountedTotal} to colour" : ""));
        }

        /// <summary>A page's areas (waits for its worker if it is still at it); null when they couldn't be found.</summary>
        PageRegions RegionsOf(int page)
        {
            try
            {
                return _pageRegions[page]?.Result;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Paint] Page {page}: its areas couldn't be found, it colours like a blank sheet: {e.Message}");
                _pageRegions[page] = null;
                return null;
            }
        }

        /// <summary>
        /// Finds every page's areas on worker threads while the game starts (a page is ~0.8 million pixels to walk
        /// through). The lines are read here, on the main thread.
        /// </summary>
        void FindPageRegions()
        {
            _pageRegions = new Task<PageRegions>[_pages.Length];
            int width = paperWidth, height = paperHeight;
            for (int i = 0; i < _pages.Length; i++)
            {
                bool[] walls;
                try
                {
                    var tex = _pages[i];
                    var src = tex.GetPixels32();
                    int sw = tex.width, sh = tex.height;
                    walls = new bool[width * height];
                    for (int y = 0; y < height; y++)
                    {
                        int sy = Mathf.Min(sh - 1, (int)((y + 0.5f) * sh / height));
                        for (int x = 0; x < width; x++)
                        {
                            int sx = Mathf.Min(sw - 1, (int)((x + 0.5f) * sw / width));
                            walls[y * width + x] = src[sy * sw + sx].a > 100;
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Paint] Page {i} isn't readable, it colours like a blank sheet: {e.Message}");
                    continue;
                }
                _pageRegions[i] = Task.Run(() => PageRegions.FromWalls(walls, width, height));
            }
        }

        public void SetMode(Mode mode)
        {
            if (mode == CurrentMode) return;
            LiftAll();
            CurrentMode = mode;
            if (mode == Mode.Camera)
            {
                if (_cameraCanvas == null)
                    _cameraCanvas = new PaintCanvas(cameraCanvasWidth, cameraCanvasHeight, _brush)
                    {
                        WetSeconds = Switched ? wetSeconds : easyWetSeconds,
                    };
                if (_feed == null) _feed = CameraFeed.Request();
                _cropValid = _framedSomeone = false;
            }
            else if (_feed != null)
            {
                CameraFeed.Release();
                _feed = null;
            }
            ResetHandTracks();
            ApplyMode();
            GameAudio.Sfx("ui_select", vary: 0f);
            Debug.Log($"[Paint] Mode {mode}");
        }

        /// <summary>The cursors start fresh: their samples were for the other way, hand or picture.</summary>
        void ResetHandTracks()
        {
            foreach (var hand in new[] { _left, _right })
            {
                hand.Track.Reset();
                hand.Fresh.Clear();
                hand.Rope.Reset();
                hand.HasCursor = false;
                hand.TailPending = false;
            }
        }

        void ApplyMode()
        {
            _canvasMat.SetTexture("_BaseMap", Canvas.Shown);
            bool paper = CurrentMode == Mode.Paper;
            int page = PageIndex;
            _lineQuad.gameObject.SetActive(paper && page >= 0);
            if (paper && page >= 0) _lineMat.SetTexture("_BaseMap", _pages[page]);
            _roomQuad.gameObject.SetActive(paper);
            _bgQuad.gameObject.SetActive(!paper || DarkPaper);   // (the light sheet is in the room's picture, in the room's light)
            if (paper)
            {
                _bg.SetTexture("_BaseMap", Texture2D.whiteTexture);   // (plain: a grain reads as dirt in a small photo)
                _bg.SetTextureScale("_BaseMap", Vector2.one);
                _bg.SetTextureOffset("_BaseMap", Vector2.zero);
                _bg.SetColor("_BaseColor", DarkPaper ? darkPaperColor : paperColor);
            }
            if (cam != null) cam.backgroundColor = WallColor;
            _laidScale = -1f;
        }

        /// <summary>Saves the picture (the sheet, or the camera picture with the painting) as a PNG on the box only.</summary>
        public void SavePhoto()
        {
            LiftAll();
            bool paper = CurrentMode == Mode.Paper;
            int w = paper ? 1408 : 1920, h = paper ? 1056 : 1080;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var cmd = new CommandBuffer { name = "Paint photo" };
            cmd.SetRenderTarget(rt);
            cmd.ClearRenderTarget(false, true, Color.black);
            cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(-0.5f, 0.5f, -0.5f, 0.5f, -1f, 1f));
            cmd.DrawMesh(_quad, Matrix4x4.identity, _bg, 0, 0);
            cmd.DrawMesh(_quad, Matrix4x4.identity, _canvasMat, 0, 0);
            if (_lineQuad.gameObject.activeSelf) cmd.DrawMesh(_quad, Matrix4x4.identity, _lineMat, 0, 0);
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Release();

            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = active;
            Hang(rt);
            RenderTexture.ReleaseTemporary(rt);
            byte[] raw = tex.GetRawTextureData();
            var format = tex.graphicsFormat;
            Destroy(tex);
            string dir = PhotoDir, path = Path.Combine(dir, $"tundu-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
            int keep = keepPhotos;
            var before = _photoTask;
            LastPhoto = path;
            _photoTask = Task.Run(() =>   // (packing it takes the box a good part of a second)
            {
                try
                {
                    before?.Wait();
                    Directory.CreateDirectory(dir);
                    File.WriteAllBytes(path, ImageConversion.EncodeArrayToPNG(raw, format, (uint)w, (uint)h));
                    var all = Directory.GetFiles(dir, "tundu-2*.png").OrderBy(f => f).ToList();   // (Vishu!'s photos are its own)
                    for (int i = 0; i < all.Count - keep; i++) File.Delete(all[i]);
                    Debug.Log($"[Paint] Photo saved: {path}");
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Paint] Photo not saved: {e.Message}");
                }
            });
            GameAudio.Sfx("paint_photo", vary: 0f);
            _flash = 1f;
            _flashColor = Color.white;
        }

        void ShowToast(string text)
        {
            _toast = text;
            _toastUntil = Time.unscaledTime + 2.5f;
        }

        void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.zKey.wasPressedThisFrame) Undo();
                if (kb.cKey.wasPressedThisFrame) Clear();
                if (kb.mKey.wasPressedThisFrame) ToggleSymmetry();
                if (kb.pKey.wasPressedThisFrame) NextPage();
                if (kb.kKey.wasPressedThisFrame) SetMode(CurrentMode == Mode.Paper ? Mode.Camera : Mode.Paper);
                if (kb.fKey.wasPressedThisFrame) SavePhoto();
                if (kb.sKey.wasPressedThisFrame) NextSize();
                if (kb.hKey.wasPressedThisFrame) SwapHands();
                if (kb.tKey.wasPressedThisFrame) SetWay(NextWay);
                for (int i = 0; i < ToolCount; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame) SelectTool((PaintTool)i);
            }
            // TV remote: ← → colour, ↑ ↓ brush; OK held for a second = the easy way / two hands (a grown-up's choice:
            // not a hand button, and not a short press a child makes by accident)
            if (RemoteInput.Left) SelectColor((ColorIndex + Palette.Length - 1) % Palette.Length);
            if (RemoteInput.Right) SelectColor((ColorIndex + 1) % Palette.Length);
            if (RemoteInput.Up) SelectTool((PaintTool)(((int)Tool + ToolCount - 1) % ToolCount));
            if (RemoteInput.Down) SelectTool((PaintTool)(((int)Tool + 1) % ToolCount));
            if (!RemoteInput.ConfirmHeld) _okHeld = 0f;
            else if (_okHeld >= 0f)
            {
                _okHeld += Time.unscaledDeltaTime;
                if (_okHeld >= WayHoldSeconds)
                {
                    _okHeld = -1f;   // once per press
                    SetWay(NextWay);
                }
            }
        }

        float _okHeld;

        /// <summary>The way OK held (or T) changes to: brush strokes, brush strokes with two hands, free, free with two
        /// hands, and round again.</summary>
        PaintWay NextWay => Way switch
        {
            PaintWay.Strokes => PaintWay.StrokesTwoHands,
            PaintWay.StrokesTwoHands => PaintWay.Easy,
            PaintWay.Easy => PaintWay.TwoHands,
            _ => PaintWay.Strokes,
        };

        // ---------------------------------------------------------------- camera picture

        void UpdateCameraPicture(Body body, float dt)
        {
            bool live = _feed != null && _feed.HasFrame;
            float imageAspect = body != null ? body.Aspect : live ? _feed.Aspect : 16f / 9f;
            float screenAspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            Rect target;
            Vector2 centre;
            if (body != null && body.ShouldersVisible && body.HipsVisible)
            {
                float u = body.TorsoLength;
                _cropUnit = _cropUnit <= 0f ? u : Mathf.Lerp(_cropUnit, u, Mathf.Clamp01(dt * 2f));
                float bottom = body.HipCenter.y - frameBelowHips * _cropUnit;
                float top = body.ShoulderCenter.y + frameAboveShoulders * _cropUnit;
                target = Fit(body.ShoulderCenter.x, (top + bottom) * 0.5f, top - bottom, imageAspect, screenAspect);
                centre = body.ShoulderCenter;
                _framedSomeone = true;
            }
            else if (_cropValid && _framedSomeone)
            {
                // the player stepped out: the picture, the painting on it and the buttons stay as they were framed
                target = _crop;
                centre = _frameCentre;
            }
            else
            {
                target = Fit(imageAspect * 0.5f, 0.5f, 1f, imageAspect, screenAspect);
                centre = new Vector2(imageAspect * 0.5f, 0.62f);
            }

            // hold the framing still while painting, so strokes stay where they were put (once it has found the player: a hand that paints at once froze it halfway)
            bool painting = _framed && _hands.Any(h => h.Pen.State == PenState.Painting || h.TailPending);
            if (Mathf.Abs(imageAspect - _cropAspect) > 0.01f) _cropValid = false;   // (another camera picture than thought until now: it isn't 16:9 on the box)
            _cropAspect = imageAspect;
            if (!_cropValid)
            {
                _framed = false;
                _crop = target;
                _frameCentre = centre;
                _cropValid = true;
            }
            else if (!painting)
            {
                float k = 1f - Mathf.Exp(-dt / 0.6f);
                bool clearMove = Vector2.Distance(target.center, _crop.center) > 0.04f * _crop.height ||
                                 Mathf.Abs(target.height / _crop.height - 1f) > 0.05f;
                if (!clearMove) _framed = _framedSomeone;
                else
                {
                    _crop = new Rect(Vector2.Lerp(_crop.position, target.position, k), Vector2.Lerp(_crop.size, target.size, k));
                    _frameCentre = Vector2.Lerp(_frameCentre, centre, k);
                }
            }

            if (live)
            {
                // raw camera image -> mirrored view: u = 1 - x / aspect, v = y
                if (_cameraLook == null && cameraCleanMaterial != null && cameraGradeMaterial != null) _cameraLook = new PaintCameraLook(cameraCleanMaterial, cameraGradeMaterial);
                var face = body != null ? (Vector2)body.Joints[(int)Joint.Nose] : new Vector2(imageAspect * 0.5f, 0.62f);
                var shown = new Rect(1f - _crop.xMax / imageAspect, _crop.yMin, _crop.width / imageAspect, _crop.height);
                _bg.SetTexture("_BaseMap", _cameraLook != null ? _cameraLook.Show(_feed, new Vector2(1f - face.x / imageAspect, face.y), shown) : _feed.Texture);
                _bg.SetTextureScale("_BaseMap", new Vector2(-_crop.width / imageAspect, _crop.height));
                _bg.SetTextureOffset("_BaseMap", new Vector2(1f - _crop.xMin / imageAspect, _crop.yMin));
                _bg.SetColor("_BaseColor", Color.white);
            }
            else
            {
                _bg.SetTexture("_BaseMap", Texture2D.whiteTexture);
                _bg.SetColor("_BaseColor", WallColor);
            }
        }

        /// <summary>A screen-shaped window on the camera image around (cx, cy), <paramref name="height"/> tall if it fits.</summary>
        static Rect Fit(float cx, float cy, float height, float imageAspect, float screenAspect)
        {
            float h = Mathf.Min(height, 1f), w = h * screenAspect;
            if (w > imageAspect)
            {
                w = imageAspect;
                h = w / screenAspect;
            }
            float x = Mathf.Clamp(cx - w * 0.5f, 0f, imageAspect - w);
            float y = Mathf.Clamp(cy - h * 0.5f, 0f, 1f - h);
            return new Rect(x, y, w, h);
        }

        // ---------------------------------------------------------------- scene objects

        static Mesh MakeQuadMesh()
        {
            var mesh = new Mesh { name = "Paint quad" };
            mesh.SetVertices(new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) });
            mesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            mesh.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            return mesh;
        }

        Transform CreateQuad(string name, Material material, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.sortingOrder = order;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        /// <summary>Scene units a HUD pixel.</summary>
        float PerPixel => cam.orthographicSize * 2f / GameHud.Height;

        /// <summary>A point of the screen (HUD pixels) in the scene (z 0).</summary>
        Vector3 ToWorld(Vector2 hud)
        {
            var origin = cam.transform.position;
            return new Vector3(origin.x + (hud.x - _guiWidth * 0.5f) * PerPixel, origin.y + (GameHud.Height * 0.5f - hud.y) * PerPixel, 0f);
        }

        void Place(Transform quad, Rect hud)
        {
            quad.position = ToWorld(hud.center);
            quad.localScale = new Vector3(hud.width * PerPixel, hud.height * PerPixel, 1f);
        }

        /// <summary>The sheet's quads (paper or camera picture, painting, page lines) where the layout puts the paper.</summary>
        void FitQuads()
        {
            Place(_bgQuad, _paper);
            Place(_canvasQuad, _paper);
            Place(_lineQuad, _paper);
        }

        // ---------------------------------------------------------------- layout

        /// <summary>
        /// Everything sits where a hand reaches it, measured in torso lengths from the player's shoulders (x to the
        /// screen's right, y down): the paper from 1.1 to the left to 1.1 to the right and from 0.87 above to 0.78
        /// below; the tools in two columns left of it (1.27 and 1.5 out), the paints in two columns right of it,
        /// the buttons in a row above (1.05 up: a hand well above the head, they are pressed rarely). The far corners of
        /// the paper, the tools and the paints are 1.1-1.25 torso lengths from the nearer shoulder; an arm
        /// reaches 1.37.
        /// </summary>
        void Layout()
        {
            float cx = _frameHud.x, sy = _frameHud.y, s = _scale;
            if (_laidScale > 0f && Mathf.Abs(cx - _laidX) < 1f && Mathf.Abs(sy - _laidY) < 1f && Mathf.Abs(s - _laidScale) < 0.5f &&
                _laidMode == CurrentMode && _laidWay == Way) return;
            _laidX = cx;
            _laidY = sy;
            _laidScale = s;
            _laidMode = CurrentMode;
            _laidWay = Way;
            // the buttons are made anew: a hand on one keeps it only by its kind
            var held = _hands?.Select(h => h.Hover).ToArray();
            _buttons.Clear();

            _paper = CurrentMode == Mode.Paper
                ? new Rect(cx - 1.1f * s, sy - PaperAbove * s, 2.2f * s, 1.65f * s)
                : new Rect(0f, 0f, _guiWidth, GameHud.Height);

            // on the camera's picture the player stands where they like: the strips stay on the screen (nearer to them, never further)
            bool camera = CurrentMode == Mode.Camera;
            float ToolX() => camera ? Mathf.Max(cx, 14f + 1.66f * s) : cx;
            float PotX() => camera ? Mathf.Min(cx, _guiWidth - 14f - 1.60f * s) : cx;
            float barY = camera ? Mathf.Clamp(sy, 14f + 0.72f * s, Mathf.Max(14f + 0.72f * s, GameHud.Height - 14f - 0.63f * s)) : sy;

            float tool = 0.225f * s;
            for (int i = 0; i < ToolCount; i++)
            {
                int column = i % 2, row = i / 2;   // the marker nearest the paper, the bucket at the bottom
                float x = ToolX() - (1.27f + 0.23f * column) * s, y = barY + (ToolsMiddle + (row - 1.5f) * 0.262f) * s;
                _buttons.Add(new Button
                {
                    Kind = ButtonKind.Tool, Index = i, Rect = Centred(x, y, tool, tool), Hold = quickHoldSeconds, Repeat = i == (int)PaintTool.Stamp,
                });
            }
            _toolBar = Around(ButtonKind.Tool, 0.0375f * s);

            float pot = 0.19f * s;
            for (int i = 0; i < Palette.Length; i++)
            {
                int column = i % 2, row = i / 2;
                float x = PotX() + (1.25f + 0.22f * column) * s, y = barY + (ColorsMiddle + (row - 2.5f) * 0.205f) * s;
                _buttons.Add(new Button { Kind = ButtonKind.Color, Index = i, Rect = Centred(x, y, pot, pot), Hold = quickHoldSeconds });
            }
            _colorBar = Around(ButtonKind.Color, 0.034f * s);

            var top = new List<(ButtonKind kind, float hold, bool repeat)> { (ButtonKind.Undo, holdSeconds, true), (ButtonKind.Clear, bigHoldSeconds, false) };
            if (CurrentMode == Mode.Paper && PageCount > 0) top.Add((ButtonKind.Page, holdSeconds + 0.1f, true));
            top.Add((ButtonKind.Size, quickHoldSeconds + 0.1f, true));
            top.Add((ButtonKind.Symmetry, holdSeconds, false));
            if (Switched) top.Add((ButtonKind.Hand, holdSeconds, false));
            top.Add((ButtonKind.Mode, bigHoldSeconds, false));
            top.Add((ButtonKind.Photo, bigHoldSeconds, false));
            float bw = 0.235f * s, bh = 0.255f * s, pitch = 0.262f * s;
            float y0 = Mathf.Max(8f, sy - (PaperAbove + 0.03f) * s - bh);
            if (camera) cx = Mathf.Clamp(cx, top.Count * pitch * 0.5f + 14f, _guiWidth - top.Count * pitch * 0.5f - 14f);
            for (int i = 0; i < top.Count; i++)
                _buttons.Add(new Button
                {
                    Kind = top[i].kind, Hold = top[i].hold, Repeat = top[i].repeat,
                    Rect = new Rect(cx + (i - (top.Count - 1) * 0.5f) * pitch - bw * 0.5f, y0, bw, bh),
                });
            _topBar = new Rect(cx - top.Count * pitch * 0.5f - 0.01f * s, y0 - 0.02f * s, top.Count * pitch + 0.02f * s, bh + 0.04f * s);

            if (held == null) return;
            for (int i = 0; i < held.Length; i++)
                if (held[i] != null)
                    _hands[i].Hover = _buttons.FirstOrDefault(b => b.Kind == held[i].Kind && b.Index == held[i].Index);
        }

        static Rect Centred(float x, float y, float w, float h) => new Rect(x - w * 0.5f, y - h * 0.5f, w, h);

        /// <summary>The panel behind all buttons of a kind.</summary>
        Rect Around(ButtonKind kind, float pad)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (var b in _buttons)
            {
                if (b.Kind != kind) continue;
                x0 = Mathf.Min(x0, b.Rect.xMin);
                y0 = Mathf.Min(y0, b.Rect.yMin);
                x1 = Mathf.Max(x1, b.Rect.xMax);
                y1 = Mathf.Max(y1, b.Rect.yMax);
            }
            return new Rect(x0 - pad, y0 - pad, x1 - x0 + 2f * pad, y1 - y0 + 2f * pad);
        }

        // ---------------------------------------------------------------- sound

        void UpdateSound(float dt)
        {
            float target = 0f;
            foreach (var hand in _hands)
            {
                bool active = Shaped ? hand.Recorder.Recording : hand.Stroke.Active;
                if (hand.Pen.State != PenState.Painting || !active || Tool == PaintTool.Stamp) continue;
                bool mouse = _bodyHands != null && _bodyHands.UsingMouse;
                target = Mathf.Max(target, mouse ? 0.6f : Mathf.Clamp(hand.Velocity.magnitude / (2.7f * _scale), 0.15f, 1f));
            }
            _brushLevel = Mathf.MoveTowards(_brushLevel, target, dt * 4f);
            _brushLoop.volume = _brushLevel * GameAudio.SfxVolume * 0.45f;
            _brushLoop.pitch = 0.85f + 0.35f * _brushLevel;
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }
}
