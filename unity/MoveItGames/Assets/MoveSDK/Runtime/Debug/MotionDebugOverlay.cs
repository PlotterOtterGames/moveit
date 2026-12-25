using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Motion
{
    /// <summary>
    /// Draws the tracked skeletons, connection stats, gesture state and an event log with IMGUI.
    /// Full-screen in the MotionDebug scene, or as a small "mirror" in a corner of a game. F1 toggles it.
    /// When calibrated it also draws the gesture thresholds (lane borders, jump and crouch lines).
    /// </summary>
    public sealed class MotionDebugOverlay : MonoBehaviour
    {
        [SerializeField] bool fullScreen = true;
        [SerializeField, Range(0.1f, 0.5f), Tooltip("Corner view height as a fraction of the screen.")]
        float cornerSize = 0.28f;
        [SerializeField] bool showStats = true;
        [SerializeField] bool showEventLog = true;
        [SerializeField] BodyGestures gestures;

        static readonly Color LeftColor = new Color(0.25f, 0.65f, 1f);
        static readonly Color RightColor = new Color(1f, 0.55f, 0.1f);
        static readonly Color MidColor = new Color(0.9f, 0.9f, 0.9f);
        static readonly Color InactiveColor = new Color(1f, 1f, 1f, 0.3f);
        static readonly Color ThresholdColor = new Color(1f, 1f, 0.2f, 0.45f);
        static readonly Color EdgeColor = new Color(1f, 0.35f, 0.31f, 0.9f);

        readonly List<string> _log = new List<string>();
        GUIStyle _label, _box;
        bool _visible = true;

        /// <summary>
        /// The mirror's quads (its background, the bones, the joints, the gesture lines, the lit edges) collected into one
        /// mesh and drawn once a frame (Resources/MoveItOverlayQuads.shader), as IMGUI would have drawn them one by one: ~35
        /// draw calls a frame with someone in view, each ~0.16 ms of the box's render thread and some of its main thread
        /// (2026-11-26). The same colours (as given, like IMGUI's tint of its white texture) and order. PerfLab's
        /// <c>mirrorbatch=0</c> draws them with IMGUI again, to compare.
        /// </summary>
        public static bool Batched = true;

        static Material _quadMaterial;
        static bool _quadShaderMissing;
        Mesh _quads;
        readonly List<Vector3> _quadVerts = new List<Vector3>(320);
        readonly List<Color32> _quadColours = new List<Color32>(320);
        readonly List<int> _quadTris = new List<int>(480);
        bool _batch;

        /// <summary>Full-screen skeleton (camera test) or the small mirror in the corner (menus and games).</summary>
        public bool FullScreen
        {
            get => fullScreen;
            set => fullScreen = value;
        }

        /// <summary>The corner view's height as a share of the screen (a screen busy at the bottom right makes it smaller,
        /// and puts it back when it goes).</summary>
        public float CornerSize
        {
            get => cornerSize;
            set => cornerSize = Mathf.Clamp(value, 0.1f, 0.5f);
        }

        /// <summary>Where the corner mirror is on a screen 1080 high and <paramref name="w"/> wide (the space OnGUI draws
        /// in), for a HUD that keeps clear of it; empty while the overlay is hidden or full-screen.</summary>
        public Rect CornerRect(float w) => _visible && !fullScreen ? Corner(w, Aspect) : Rect.zero;

        static float Aspect
        {
            get
            {
                var system = MotionSystem.Instance;
                return system != null && system.ActiveBody != null ? system.ActiveBody.Aspect : 16f / 9f;
            }
        }

        Rect Corner(float w, float aspect)
        {
            const float h = 1080f;
            return new Rect(w - h * cornerSize * aspect - 20, h - h * cornerSize - 20, h * cornerSize * aspect, h * cornerSize);
        }

        /// <summary>Show or hide the overlay (F1 toggles it too).</summary>
        public bool Visible
        {
            get => _visible;
            set => _visible = value;
        }

        void Awake()
        {
            if (gestures == null) gestures = FindAnyObjectByType<BodyGestures>();
            useGUILayout = false;   // OnGUI uses no GUILayout: no layout pass every frame
        }

        void OnEnable()
        {
            if (gestures != null) gestures.OnGesture += LogGesture;
        }

        void OnDisable()
        {
            if (gestures != null) gestures.OnGesture -= LogGesture;
        }

        void OnDestroy()
        {
            if (_quads != null) Destroy(_quads);
        }

        void LogGesture(Gesture g)
        {
            _log.Insert(0, $"{Time.time,7:0.00}s  {g}");
            if (_log.Count > 10) _log.RemoveAt(_log.Count - 1);
        }

        void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.f1Key.wasPressedThisFrame) _visible = !_visible;
        }

        void OnGUI()
        {
            if (!_visible) return;
            // nothing here takes input: every piece only draws, and IMGUI draws only on the repaint (the remote's key
            // events reach every OnGUI too)
            if (Event.current.type != EventType.Repaint) return;
            float scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = 1080f;
            EnsureStyles();

            var system = MotionSystem.Instance;
            float aspect = Aspect;
            Rect view = fullScreen ? FitAspect(new Rect(0, 0, w, h), aspect) : Corner(w, aspect);

            _batch = Batched && QuadMaterial() != null;
            Fill(view, new Color(0, 0, 0, fullScreen ? 0.85f : 0.55f));

            if (system != null)
            {
                if (gestures != null && gestures.IsCalibrated && system.ActiveBody != null) DrawThresholds(view, aspect);
                foreach (var body in system.Tracker.Bodies) DrawBody(view, body, body == system.ActiveBody);
                if (gestures != null && system.ActiveBody != null)
                {
                    // Before a round (a screen asks the player to stand where the game needs them): the game's whole area.
                    // During one: the body itself, so stepping around inside the area doesn't light anything.
                    bool beforeRound = !gestures.IsCalibrated || Time.frameCount - gestures.PlacementShownFrame <= 2;
                    DrawEdges(view, (beforeRound ? gestures.Placement : gestures.InPlay).Edges);
                }
            }
            FlushQuads();   // the quads under the words, as they came

            if (system != null && !system.IsConnected)
                GUI.Label(new Rect(view.x + 10, view.y + view.height / 2 - 20, view.width - 20, 40),
                    fullScreen ? "Waiting for motion service on UDP 5005...  (python main.py --preview)" : Application.isMobilePlatform ? "" : "no motion service", _label);

            if (fullScreen && showStats) DrawStats(system);
        }

        static Material QuadMaterial()
        {
            if (_quadMaterial != null || _quadShaderMissing) return _quadMaterial;
            var shader = Resources.Load<Shader>("MoveItOverlayQuads");
            if (shader == null || !shader.isSupported)
            {
                _quadShaderMissing = true;   // IMGUI draws them, as before
                return null;
            }
            _quadMaterial = new Material(shader) { name = "Skeleton mirror", hideFlags = HideFlags.HideAndDontSave };
            return _quadMaterial;
        }

        /// <summary>A rectangle in OnGUI's space (1080 high) in one colour: collected for the batch, or IMGUI's tinted white
        /// texture.</summary>
        void Fill(Rect r, Color colour)
        {
            if (!_batch)
            {
                GUI.color = colour;
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = Color.white;
                return;
            }
            AddQuad(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), colour);
        }

        void AddQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colour)
        {
            int n = _quadVerts.Count;
            _quadVerts.Add(a);
            _quadVerts.Add(b);
            _quadVerts.Add(c);
            _quadVerts.Add(d);
            Color32 c32 = colour;
            _quadColours.Add(c32);
            _quadColours.Add(c32);
            _quadColours.Add(c32);
            _quadColours.Add(c32);
            _quadTris.Add(n);
            _quadTris.Add(n + 1);
            _quadTris.Add(n + 2);
            _quadTris.Add(n);
            _quadTris.Add(n + 2);
            _quadTris.Add(n + 3);
        }

        /// <summary>Draws the collected quads in one call (OnGUI's repaint, with GUI.matrix), as HudBatch does.</summary>
        void FlushQuads()
        {
            if (!_batch || _quadVerts.Count == 0) return;
            if (_quads == null)
            {
                _quads = new Mesh { name = "Skeleton mirror", hideFlags = HideFlags.HideAndDontSave };
                _quads.MarkDynamic();
            }
            _quads.Clear();
            _quads.SetVertices(_quadVerts);
            _quads.SetColors(_quadColours);
            _quads.SetTriangles(_quadTris, 0, false);
            _quads.bounds = new Bounds(Vector3.zero, new Vector3(1e6f, 1e6f, 10f));
            if (_quadMaterial.SetPass(0))
            {
                GL.PushMatrix();
                GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);   // IMGUI's screen: y down
                Graphics.DrawMeshNow(_quads, GUI.matrix);
                GL.PopMatrix();
            }
            _quadVerts.Clear();
            _quadColours.Clear();
            _quadTris.Clear();
        }

        void DrawStats(MotionSystem system)
        {
            var lines = new List<string>();
            if (system == null) lines.Add("No MotionSystem in scene");
            else
            {
                lines.Add(system.IsConnected
                    ? $"{system.Source}   service {system.ServiceFps:0.0} fps   camera {system.CameraFps:0} fps   inference {system.InferenceMs:0.0} ms   latency {system.LatencyMs:0} ms"
                    : "Motion service: not connected");
                lines.Add($"people {system.Tracker.Bodies.Count}   active id {(system.ActiveBody != null ? system.ActiveBody.Id.ToString() : "-")}");
            }
            if (gestures != null)
            {
                lines.Add((gestures.IsCalibrated
                    ? "calibrated"
                    : gestures.HasPlayer ? $"calibrating... stand still {gestures.CalibrationProgress * 100:0}%" : "no player")
                    + $"   placement {gestures.Placement.Issue} ({gestures.Placement.Edges})   in play {gestures.InPlay.Issue}");
                lines.Add($"lane {gestures.Lane,2}   lateral {gestures.LateralOffset,5:0.00}   vertical {gestures.VerticalOffset,5:0.00}   v-speed {gestures.VerticalSpeed,5:0.0}");
                lines.Add($"{(gestures.IsJumping ? "JUMPING  " : "")}{(gestures.IsCrouching ? "CROUCHING  " : "")}{(gestures.AreHandsUp ? "HANDS UP" : "")}");
            }
            if (showEventLog)
            {
                lines.Add("");
                lines.AddRange(_log);
            }
            float height = lines.Count * 30 + 20;
            GUI.Box(new Rect(10, 10, 760, height), GUIContent.none, _box);
            for (int i = 0; i < lines.Count; i++)
                GUI.Label(new Rect(22, 18 + i * 30, 740, 30), lines[i], _label);
            GUI.Label(new Rect(22, 1080 - 40, 900, 30), "F1 hide/show   |   keyboard: arrows/A-D lanes, Space jump, Down crouch, Enter confirm", _label);
        }

        /// <summary>The skeleton as it is this frame (<see cref="Body.Shown"/>: interpolated on the camera's clock; the
        /// newest pose as it arrived moved in 30 Hz steps, uneven ones on a 30 fps screen).</summary>
        void DrawBody(Rect view, Body body, bool active)
        {
            var shown = body.Shown;
            foreach (var (a, b) in Skeleton.Bones)
            {
                if (!body.IsVisible(a, 0.3f) || !body.IsVisible(b, 0.3f)) continue;
                var color = !active ? InactiveColor
                    : Skeleton.IsLeft(a) && Skeleton.IsLeft(b) ? LeftColor
                    : Skeleton.IsRight(a) && Skeleton.IsRight(b) ? RightColor
                    : MidColor;
                DrawLine(ToGui(view, body, shown[(int)a]), ToGui(view, body, shown[(int)b]), color, fullScreen ? 6f : 3f);
            }
            for (int i = 0; i < Skeleton.JointCount; i++)
            {
                var j = (Joint)i;
                if (!body.IsVisible(j, 0.3f)) continue;
                var p = ToGui(view, body, shown[i]);
                float s = fullScreen ? 12f : 6f;
                Fill(new Rect(p.x - s / 2, p.y - s / 2, s, s), active ? Color.white : InactiveColor);
            }
        }

        void DrawThresholds(Rect view, float aspect)
        {
            float u = gestures.BaselineTorso;
            float x0 = gestures.BaselineX, y0 = gestures.BaselineY;
            LaneLine(view, aspect, x0 - gestures.LaneEnter * u);
            LaneLine(view, aspect, x0 + gestures.LaneEnter * u);
            HeightLine(view, y0 + gestures.JumpRise * u, 2f);
            HeightLine(view, y0, 1f);
            HeightLine(view, y0 - gestures.CrouchEnter * u, 2f);
        }

        void LaneLine(Rect view, float aspect, float x)
        {
            float gx = view.x + x / aspect * view.width;
            DrawLine(new Vector2(gx, view.y), new Vector2(gx, view.yMax), ThresholdColor, 2f);
        }

        void HeightLine(Rect view, float y, float width)
        {
            float gy = view.y + (1f - y) * view.height;
            DrawLine(new Vector2(view.x, gy), new Vector2(view.xMax, gy), ThresholdColor, width);
        }

        /// <summary>
        /// Like Kinect's samples drew its ClippedEdges: the picture's edges the body crosses, or has too little room before
        /// for the game (<see cref="PlacementCheck"/>), light up.
        /// </summary>
        void DrawEdges(Rect view, PictureEdges edges)
        {
            if (edges == PictureEdges.None) return;
            float t = fullScreen ? 12f : 6f;
            if ((edges & PictureEdges.Left) != 0) Fill(new Rect(view.x, view.y, t, view.height), EdgeColor);
            if ((edges & PictureEdges.Right) != 0) Fill(new Rect(view.xMax - t, view.y, t, view.height), EdgeColor);
            if ((edges & PictureEdges.Top) != 0) Fill(new Rect(view.x, view.y, view.width, t), EdgeColor);
            if ((edges & PictureEdges.Bottom) != 0) Fill(new Rect(view.x, view.yMax - t, view.width, t), EdgeColor);
        }

        static Vector2 ToGui(Rect view, Body body, Vector3 p) =>
            new Vector2(view.x + p.x / body.Aspect * view.width, view.y + (1f - p.y) * view.height);

        /// <summary>A bar <paramref name="width"/> wide from a to b: the white texture under a turned GUI.matrix for IMGUI,
        /// its four corners for the batch (the same turn).</summary>
        void DrawLine(Vector2 a, Vector2 b, Color color, float width)
        {
            var d = b - a;
            float length = d.magnitude;
            if (length < 0.01f) return;
            if (_batch)
            {
                // the rectangle (0, -width / 2, length, width) turned by d's angle about a: x along d, y across it
                Vector2 across = new Vector2(-d.y, d.x) * (width / 2f / length);
                AddQuad(a - across, b - across, b + across, a + across, color);
                return;
            }
            var matrix = GUI.matrix;
            GUI.color = color;
            // Rotated inside the 1080-high scale: GUIUtility.RotateAroundPivot takes its pivot in screen pixels, so on any
            // other screen height it turned every bone that isn't level around the wrong point (only level ones showed).
            GUI.matrix = matrix * Matrix4x4.TRS(a, Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg), Vector3.one);
            GUI.DrawTexture(new Rect(0f, -width / 2, length, width), Texture2D.whiteTexture);
            GUI.matrix = matrix;
            GUI.color = Color.white;
        }

        static Rect FitAspect(Rect area, float aspect)
        {
            float width = Mathf.Min(area.width, area.height * aspect);
            float height = width / aspect;
            return new Rect(area.x + (area.width - width) / 2, area.y + (area.height - height) / 2, width, height);
        }

        void EnsureStyles()
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 22, richText = false };
            _label.normal.textColor = Color.white;
            _box = new GUIStyle(GUI.skin.box);
        }
    }
}
