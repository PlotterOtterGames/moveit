using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace MoveIt.Motion
{
    /// <summary>
    /// Runs the on-device motion service (camera + pose AI, the Java library in
    /// Assets/Plugins/Android/MoveItMotion.androidlib) on Android. It sends skeletons to <see cref="MotionSystem"/>
    /// over localhost exactly like the PC service, so nothing else in the game changes.
    /// In the editor and on PC this does nothing: run motion-service-py/main.py instead.
    /// </summary>
    public static class AndroidMotionService
    {
        [Serializable]
        public sealed class Status
        {
            /// <summary>"editor", "stopped", "starting", "running", "paused", "no-permission", "no-camera", "error".</summary>
            public string state = "stopped";
            public string camera = "";
            public string @delegate = "";
            public string model = "";
            public float fps;
            public float inf;
            public float cam;
            /// <summary>Over the last ~5 s: camera frames the AI never saw (busy with the one before), -1 before the first count.</summary>
            public int skipped = -1;
            /// <summary>Over the last ~5 s: times the AI lost the person it followed (it then runs the person detector again).</summary>
            public int lost = -1;
            /// <summary>How old a frame is when its analysis starts (ms), and the clock the camera stamps frames on.</summary>
            public float age;
            public string clock = "";
            public string error = "";
        }

        /// <summary>"auto" (full model, lite if the device is too slow), "full" or "lite".</summary>
        public static string Model = "auto";

        public static Status Current { get; private set; } = new Status { state = Application.isEditor ? "editor" : "stopped" };
        public static bool NeedsPermission => Current.state == "no-permission";
        public static bool IsSupported => Application.platform == RuntimePlatform.Android;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!IsSupported) return;
            var go = new GameObject("Android Motion Service") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>();
        }

        /// <summary>Saves the next camera frame on the device (camera test screen). Returns its path, or "".</summary>
        public static string RequestSnapshot()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var service = new AndroidJavaClass("al.moveit.motion.MotionService");
                return service.CallStatic<string>("requestSnapshot");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AndroidMotion] Snapshot failed: {e.Message}");
            }
#endif
            return "";
        }

        /// <summary>Ask Android for the camera again (Settings → Kamera when permission was refused).</summary>
        public static void RequestPermission() => Runner.Instance?.StartWithPermission();

        /// <summary>Switches the pose model while the service runs: "auto", "full" or "lite".</summary>
        public static void SetModel(string model)
        {
            // "auto" goes to the service every time (each scene load asks): there it tries full again if it had fallen
            // back to lite (until 2026-11-21 a fallback lasted the whole session: Pikturo! ran lite through the user's play
            // test because the home screen had asked for "auto" too)
            if (model == Model && model != "auto") return;
            Model = model;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var service = new AndroidJavaClass("al.moveit.motion.MotionService");
                service.CallStatic("setModel", model);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AndroidMotion] setModel failed: {e.Message}");
            }
#endif
        }

        /// <summary>Up to how many people the pose AI follows now (1 or 2).</summary>
        public static int People { get; private set; } = 1;
        static float _peopleRate;
        static bool _peopleTwin, _peopleBench;
        static (int max, float rate, bool twin) _wanted = (1, 0f, false);

        /// <summary>PerfLab's people=, npurate=, twin=, npubench=: used instead of what the games ask for (null = the
        /// games'). bench: the NPU runs that many fixed crops as if they were people (their cost, nobody needed).</summary>
        public static (int max, float rate, bool twin, bool bench)? PeopleOverride
        {
            get => _override;
            set
            {
                _override = value;
                SetPeople(_wanted.max, _wanted.rate, _wanted.twin);
            }
        }
        static (int max, float rate, bool twin, bool bench)? _override;

        /// <summary>
        /// Up to how many people the pose AI follows (1 or 2: a two-player game asks for 2 while it wants a second player)
        /// and, on the box's NPU, the landmark model's runs per second shared by them while two are followed (0 = each
        /// every frame; 30 = they take turns, ~15 poses a second each, the same NPU load as one player). Going back to one:
        /// <paramref name="keep"/> (that body's <see cref="Body.ServiceTrack"/>) stays followed. <paramref name="twin"/>:
        /// one person's landmarks run twice, a second player's cost without one (PerfLab). Every scene starts with one
        /// (<c>BoxGraphics</c>). The PC service takes <c>--num-poses 2</c> instead.
        /// </summary>
        public static void SetPeople(int max, float runsPerSecond = 0f, bool twin = false, int keep = 0)
        {
            _wanted = (max, runsPerSecond, twin);
            if (max < 2) SetFocus(0);   // one person: nobody to share with
            bool bench = false;
            if (PeopleOverride.HasValue) (max, runsPerSecond, twin, bench) = PeopleOverride.Value;
            max = Mathf.Clamp(max, 1, 2);
            if (max == People && runsPerSecond == _peopleRate && twin == _peopleTwin && bench == _peopleBench) return;
            People = max;
            _peopleRate = runsPerSecond;
            _peopleTwin = twin;
            _peopleBench = bench;
            Debug.Log($"[AndroidMotion] People: up to {max}" + (max > 1 ? $", {runsPerSecond:0} landmark runs/s" : "") +
                      (twin ? ", twin" : "") + (bench ? ", bench" : "") + (keep > 0 ? $", keeping track {keep}" : ""));
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var service = new AndroidJavaClass("al.moveit.motion.MotionService");
                service.CallStatic("setPeople", max, runsPerSecond, twin, keep, bench);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AndroidMotion] setPeople failed: {e.Message}");
            }
#endif
        }

        /// <summary>The track (<see cref="Body.ServiceTrack"/>) that has the focus now (0 = nobody), and its share.</summary>
        public static int FocusTrack { get; private set; }
        static float _focusShare;

        /// <summary>
        /// While two people share the box's landmark runs (<see cref="SetPeople"/> with a budget): the body followed as
        /// <paramref name="track"/> (its <see cref="Body.ServiceTrack"/>) gets <paramref name="share"/> of them (0.67 = two
        /// frames in three, ~20 poses a second; the other ~10), 0 = they take turns evenly (~15 each). For the player who has
        /// to move now (2026-11-12, Tenis!: the one the ball is coming to; at 15 poses a second a third of the strong swings
        /// went unseen and the rest came ~30 ms later). Cheap to call every frame: only a change reaches the service. The PC
        /// service runs everyone every frame and ignores it.
        /// </summary>
        public static void SetFocus(int track, float share = 0.67f)
        {
            if (track <= 0) share = 0f;
            if (track == FocusTrack && Mathf.Approximately(share, _focusShare)) return;
            FocusTrack = track;
            _focusShare = share;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var service = new AndroidJavaClass("al.moveit.motion.MotionService");
                service.CallStatic("setFocus", track, share);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AndroidMotion] setFocus failed: {e.Message}");
            }
#endif
        }

        static string _cameraSize = "";

        /// <summary>The camera frame size to ask for: "" = the default, the camera's fast mode where the box has one (640 x 480
        /// at 120 frames a second on the X98K Pro, the freshest pictures for the pose AI; since 2026-12-21), "1024x768" = its
        /// sharp picture at 30 (<c>BoxGraphics</c>: a game that shows the camera large). PerfLab's camera= too.</summary>
        public static void SetCameraSize(string size)
        {
            if (size == _cameraSize) return;
            _cameraSize = size;
            int x = size.IndexOf('x');
            int width = 0, height = 0;
            if (x > 0 && (!int.TryParse(size.Substring(0, x), out width) || !int.TryParse(size.Substring(x + 1), out height)))
                width = height = 0;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var service = new AndroidJavaClass("al.moveit.motion.MotionService");
                service.CallStatic("setCameraSize", width, height);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AndroidMotion] setCameraSize failed: {e.Message}");
            }
#endif
        }

        static float _poseRate;

        /// <summary>Poses a second at most while the camera runs in its fast mode (0 = the service's default): PerfLab's
        /// poserate=.</summary>
        public static void SetPoseRate(float perSecond)
        {
            if (Mathf.Approximately(perSecond, _poseRate)) return;
            _poseRate = perSecond;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var service = new AndroidJavaClass("al.moveit.motion.MotionService");
                service.CallStatic("setPoseRate", perSecond);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AndroidMotion] setPoseRate failed: {e.Message}");
            }
#endif
        }

        static string _cameraFrames = "";

        /// <summary>The camera frames' format: "1" = the camera's own YUV, read in place by the pose engine (only the
        /// pixels it needs converted), "0" = RGBA converted by CameraX on its own thread first, "" = the default:
        /// PerfLab's yuv=, for comparing the two on the box (docs/hardware.md "The camera frames as YUV").</summary>
        public static void SetCameraFrames(string frames)
        {
            if (frames == _cameraFrames) return;
            _cameraFrames = frames;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var service = new AndroidJavaClass("al.moveit.motion.MotionService");
                service.CallStatic("setCameraFrames", frames);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AndroidMotion] setCameraFrames failed: {e.Message}");
            }
#endif
        }

        static bool _cameraGone;

        /// <summary>As if the camera had been pulled out (PerfLab's camgone=1), or plugged in again: for trying it without a hand at the box.</summary>
        public static void SetCameraGone(bool gone)
        {
            if (gone == _cameraGone) return;
            _cameraGone = gone;
#if UNITY_ANDROID && !UNITY_EDITOR
            using var service = new AndroidJavaClass("al.moveit.motion.MotionService");
            service.CallStatic("setCameraGone", gone);
#endif
        }

        /// <summary>The service says this now (tests; the editor has no service of its own).</summary>
        public static void Pretend(string state) => Current = new Status { state = state };

        static bool _cameraOff;

        /// <summary>The camera and its pose AI off (true) or on again: PerfLab's camoff=1, for measuring what the always-on
        /// camera costs the box (docs/hardware.md "Fixed clocks and the heat they hold"). The app's next pause and resume
        /// turns it on again.</summary>
        public static void SetCameraOff(bool off)
        {
            if (off == _cameraOff) return;
            _cameraOff = off;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (off)
                {
                    using var service = new AndroidJavaClass("al.moveit.motion.MotionService");
                    service.CallStatic("pause");
                    Debug.Log("[AndroidMotion] Camera off (PerfLab)");
                }
                else Runner.Instance?.StartWithPermission();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AndroidMotion] camera off/on failed: {e.Message}");
            }
#endif
        }

        sealed class Runner : MonoBehaviour
        {
            public static Runner Instance;
            float _nextStatus;

            void Awake() => Instance = this;

            void Start() => StartWithPermission();

            public void StartWithPermission()
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (Permission.HasUserAuthorizedPermission(Permission.Camera))
                {
                    StartService();
                    return;
                }
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => StartService();
                callbacks.PermissionDenied += _ => Current = new Status { state = "no-permission" };
                callbacks.PermissionDeniedAndDontAskAgain += _ => Current = new Status { state = "no-permission" };
                Permission.RequestUserPermission(Permission.Camera, callbacks);
#endif
            }

            void StartService()
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    int port = MotionSystem.Instance != null ? MotionSystem.Instance.Port : 5005;
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    using var service = new AndroidJavaClass("al.moveit.motion.MotionService");
                    service.CallStatic("start", activity, port, Model);
                    Debug.Log($"[AndroidMotion] Started (port {port}, model {Model})");
                }
                catch (Exception e)
                {
                    Current = new Status { state = "error", error = e.Message };
                    Debug.LogError($"[AndroidMotion] Could not start: {e}");
                }
#endif
            }

            void OnApplicationPause(bool paused)
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (paused)
                {
                    using var service = new AndroidJavaClass("al.moveit.motion.MotionService");
                    service.CallStatic("pause");
                }
                else StartWithPermission();
#endif
            }

            void Update()
            {
                if (Time.unscaledTime < _nextStatus) return;
                _nextStatus = Time.unscaledTime + 1f;
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    using var service = new AndroidJavaClass("al.moveit.motion.MotionService");
                    var status = JsonUtility.FromJson<Status>(service.CallStatic<string>("getStatus"));
                    if (status != null && !(NeedsPermission && status.state == "stopped")) Current = status;
                }
                catch (Exception e)
                {
                    Current = new Status { state = "error", error = e.Message };
                }
#endif
            }
        }
    }
}
