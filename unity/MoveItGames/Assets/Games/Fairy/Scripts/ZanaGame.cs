using System;
using System.Collections.Generic;
using System.Globalization;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Fairy
{
    /// <summary>
    /// Zana!: the fairy of the night sky and three kids with golden horns in a magic wood. Imps, biting flowers and trolls come for the
    /// kids (the code calls them shadows); each wears a sign as a shining rune, and whoever draws it in the air with the wand breaks the spell: a small animal is
    /// itself again (<see cref="Night"/>). The star of the wand fills; full, both arms up let it go.
    ///
    /// Made anew on 2026-12-24 (the user: "the performance is bad, the vibe is off, it looks a bit ai generated ... the staff doesnt follow the hand well. its
    /// not that fun either"): short signs read as the hand swishes them instead of spells to draw and wait for, somebody to look after instead of a tree's health,
    /// a rendered garden with the light of three hours, a wand at the hand (<see cref="Wand"/>), hardly a word on the screen. A new look on 2026-12-25 ("way too heavy and
    /// realistic ... i also hate the enemies and the design of the main fairy"; then, of three richer fairies, the second): the fairy of the night, runes on bodies, the magic wood.
    /// </summary>
    public sealed partial class ZanaGame : MonoBehaviour
    {
        public enum State { Title, Playing, Lost, Won }

        [SerializeField] Camera cam;
        [SerializeField] ZanaKit kit = new ZanaKit();

        const string Kept = "zana.nights";
        static readonly PlayArea Area = new PlayArea(BodyPart.Hips, side: 0.35f, above: 0.35f), TwoArea = new PlayArea(BodyPart.Hips, side: 0.3f, above: 0.35f);
        static readonly Color[] Lights = { ZanaFx.Gold, new Color32(255, 150, 190, 255) };

        sealed class Player
        {
            public readonly Wand Wand = new Wand();
            public readonly List<Vector2> Trail = new List<Vector2>(64);
            public readonly List<float> TrailAt = new List<float>(64);
            public Body Body;
            public double Last;
            public float Unit, Shed, Busy, CastAge = 9f;
            public bool Held, WasUp;
            public Vector2 At, Speed;
            /// <summary>The last sign it drew, as it was drawn.</summary>
            public Vector2[] Drawn;
            public Color DrawnIn;
            public NightPilot Pilot;
            public Vector2 PilotAt, PilotFrom;
            public float Tilt, Show;

            public void Reset()
            {
                Wand.Reset();
                Trail.Clear();
                TrailAt.Clear();
                Last = 0;
                Unit = 0f;
                Held = false;
                Drawn = null;
                Show = 0f;
            }
        }

        State _state;
        float _time, _now, _idle;
        bool _paused, _two;
        int _number = 1, _wonBells;
        Night _night;
        ZanaProgress _progress;
        BodyInput _input;
        MotionDebugOverlay _mirror;
        bool _mirrorWas;
        readonly PlayerSlots _slots = new PlayerSlots { Area = TwoArea };
        readonly Player[] _players = { new Player(), new Player() };
        readonly List<(int hand, SignRead read)> _reads = new List<(int, SignRead)>();
        ZanaStage _stage;
        ZanaPaint _under, _over;
        ZanaHud _hud;
        float _readySince = -1f, _clockFullFor, _changed = 9f, _comboAt = -9f, _speedUp = 1f;
        int _combo;

        // ---- tests and measurements
        /// <summary>The game plays itself (<see cref="NightPilot"/>); nothing is saved.</summary>
        public static bool Autopilot;
        public static bool Saving = true;
        /// <summary>The seed of the next night (0: chance).</summary>
        public static int Seed;
        public State Now => _state;
        public Night Night => _night;
        public ZanaProgress Progress => _progress;
        public Wand WandOf(int k) => _players[k].Wand;
        public bool WandAt(int k, out Vector2 px) { px = _players[k].At; return _players[k].Held; }
        public ZanaStage Stage => _stage;
        /// <summary>Signs read from players so far.</summary>
        public int Read { get; private set; }
        public event Action<int, Sign, int> Cast;
        public float SpeedUp { set => _speedUp = value; }
        public void TestStart(int night, bool two = false, int known = 0) { _two = two; _number = night; _progress.Known |= known; Begin(); }
        public bool Two => _two;

        void Start()
        {
            useGUILayout = false;
            SmoothEdges(true);
            _input = BodyInput.Instance != null ? BodyInput.Instance : FindAnyObjectByType<BodyInput>();
            PlayerGate.Use(_input, Area);
            if (cam == null) cam = Camera.main;
            _stage = new ZanaStage(cam, kit, transform);
            _under = new ZanaPaint(kit, "Under", (int)RenderQueue.Background + 10, transform);
            _over = new ZanaPaint(kit, "Over", (int)RenderQueue.Transparent + 50, transform);
            _hud = new ZanaHud(_over);
            MakeCast();
            // the skeleton in the corner is for finding a camera's place: here the wand shows that one is seen
            if (MotionSystem.Instance != null)
            {
                _mirror = MotionSystem.Instance.GetComponentInChildren<MotionDebugOverlay>(true);
                if (_mirror != null) { _mirrorWas = _mirror.enabled; _mirror.enabled = false; }
            }
            foreach (string sound in Sounds) _sounds.Add(Resources.LoadAsync<AudioClip>("Sfx/" + sound));   // (loaded when first played, a sound holds that picture up on the box: Pikturo!'s first strokes)
            _progress = ZanaProgress.Load(PlayerPrefs.GetString(Kept, ""));
            _two = _progress.Two;
            switch (PerfSwitches.Get("mode")) { case "together": _two = true; break; case "solo": _two = false; break; }
            _number = _progress.Open;
            if (int.TryParse(PerfSwitches.Get("night"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0) _number = n;
            Go(State.Title);
        }

        static readonly string[] Sounds =
        {
            "zana_begin", "zana_bell", "zana_bleat", "zana_blow", "zana_catch", "zana_free", "zana_full", "zana_gone", "zana_grab", "zana_great", "zana_greatfree", "zana_growl", "zana_lost", "zana_note", "zana_swish",
            "zana_turn", "fairy_sparkle", "count", "ui_move", "ui_select",
        };
        readonly List<ResourceRequest> _sounds = new List<ResourceRequest>();

        int _samplesBefore;

        /// <summary>Everybody in the garden is a real mesh over a picture: their edges need smoothing (four samples a pixel; the chip keeps them in its tiles, as in Vishu!). PerfLab: msaa=1|2|4.</summary>
        void SmoothEdges(bool on)
        {
            if (!(GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)) return;
            if (on)
            {
                _samplesBefore = urp.msaaSampleCount;
                urp.msaaSampleCount = int.TryParse(PerfSwitches.Get("msaa"), out int n) ? n : 4;
            }
            else if (_samplesBefore > 0) urp.msaaSampleCount = _samplesBefore;
            QualitySettings.antiAliasing = urp.msaaSampleCount > 1 ? urp.msaaSampleCount : 0;       // (the screen itself: the camera draws straight into it)
        }

        void OnDestroy()
        {
            SmoothEdges(false);
            _stage?.Destroy();
            _under?.Destroy();
            _over?.Destroy();
            _zana?.Destroy();
            if (_mirror != null) _mirror.enabled = _mirrorWas;
            BoxGraphics.FpsSetElsewhere = false;
            if (_measured) Autopilot = false;
        }

        void Save()
        {
            if (Autopilot || !Saving) return;
            PlayerPrefs.SetString(Kept, _progress.Save());
            PlayerPrefs.Save();
        }

        void Go(State s)
        {
            _state = s;
            _time = 0f;
            _readySince = -1f;
            _slots.ClearReady();
            Debug.Log($"[Zana] {s}" + (s == State.Title ? $", night {_number} of {_progress.Open}" : ""));
            switch (s)
            {
                case State.Title:
                    ClearCast();
                    _night = null;
                    _stage.Show(Hour.Dusk);
                    _stage.Look(new Vector2(0f, 4f), 1.10f, true);
                    Song("zana_dusk");
                    break;
                case State.Playing:
                    _stage.Look(Vector2.zero, 1f);
                    break;
                case State.Lost:
                    _stage.Look(new Vector2(0f, 4f), 1.08f);
                    GameAudio.StopMusic(1.2f);
                    GameAudio.Sfx("zana_lost", 0.8f, 1f, 0f);
                    break;
                case State.Won:
                    _stage.Look(new Vector2(0f, 4f), 1.05f);
                    GameAudio.Jingle("zana_won");
                    break;
            }
        }

        void Song(string name)
        {
            if (_song == name) return;
            _song = name;
            GameAudio.PlayMusic(name, 0.8f);
        }
        string _song;

        void Begin()
        {
            ClearCast();
            int seed = Seed != 0 ? Seed : UnityEngine.Random.Range(1, 100000);
            _night = new Night(_number, _two ? 2 : 1, seed, Autopilot ? 63 : _progress.Known);
            for (int k = 0; k < 2; k++)
            {
                _players[k].Reset();
                _players[k].Pilot = null;
            }
            _paused = false;
            _combo = 0;
            _clockFullFor = 0f;
            _stage.Show(_night.Hour);
            Song(SongOf(_night.Hour));
            GameAudio.Sfx("zana_begin", 0.7f, 1f, 0f);
            if (!_two) { if (_input != null && _input.Gestures != null) _input.Gestures.Recenter(); }
            else _slots.Recenter();
            Go(State.Playing);
        }

        static string SongOf(Hour h) => h == Hour.Dusk ? "zana_dusk" : h == Hour.Night ? "zana_night" : "zana_dawn";

        // ------------------------------------------------------------------------------------------------ a frame

        void Update()
        {
            KeepPace();
            if (GameNavigation.HandleCommonKeys(_state == State.Playing)) return;
            Measured();
            float real = Mathf.Min(Time.deltaTime, 0.1f), dt = real * _speedUp;
            _time += real;
            _now += dt;
            _changed += real;
            _stage.Tick(real);
            See(real);
            switch (_state)
            {
                case State.Title:
                    Choose();
                    if (Autopilot && _time > 1f || ReadyToGo()) Begin();
                    break;
                case State.Playing:
                    Play(dt);
                    break;
                case State.Lost:
                    if (_time > 1.6f && (Autopilot || StartPressed()))
                    {
                        _night.Again();
                        _stage.Show(_night.Hour);
                        _song = null;
                        Song(SongOf(_night.Hour));
                        Go(State.Playing);
                    }
                    break;
                case State.Won:
                    if (_time > 3.2f && (Autopilot && _time > 6f || StartPressed()))
                    {
                        _number = Mathf.Min(_number + 1, Autopilot ? 99 : _progress.Open);
                        Begin();
                    }
                    else if (_time > 45f) Go(State.Title);
                    break;
            }
            MoveCast(dt);
            Draw(real);
        }

        void Play(float dt)
        {
            bool wait = !Autopilot && (_two ? !SeenBoth() : _input != null && PlayerGate.State(_input) != GateState.NoService && PlayerGate.ShouldPause(_input));
            if (wait != _paused)
            {
                _paused = wait;
                foreach (var p in _players) p.Wand.Reset();
                GameAudio.Sfx("count", 0.5f, 1f, 0f);
            }
            if (_paused) return;
            int wanted = _night.Wanted;
            for (int k = 0; k < Players; k++)
            {
                var p = _players[k];
                p.Wand.Wanted = wanted;
                if (Autopilot) { Pilot(k, dt); continue; }
                // the clock blown: both arms up (once a raise)
                bool up = p.Wand.BothUp || k == 0 && Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
                if (up && !p.WasUp && _night.ClockIsFull) _night.Blow(k);
                p.WasUp = up;
                if (p.Held && _night.Firefly != null && Vector2.Distance(p.At, FireflyPx()) < 92f) _night.Catch(k);
            }
            _night.Step(dt);
            _clockFullFor = _night.ClockIsFull ? _clockFullFor + dt : 0f;
            Tell();
            if (_night.Now == Night.Stage.Lost && _state == State.Playing && _night.Since > 0.8f) Go(State.Lost);
            else if (_night.Now == Night.Stage.Won && _state == State.Playing && _night.Since > 2.2f)
            {
                _wonBells = _night.Bells;
                _progress.Win(_night.Number, _wonBells);
                _progress.Known |= _night.Known;
                _progress.Freed += _night.Freed.Count;
                Save();
                Debug.Log($"[Zana] Night {_night.Number} won: {_wonBells} bells, {_night.Freed.Count} freed, {_night.Signs} signs, lost {_night.Lost} times, {_night.Time:0} s");
                Go(State.Won);
            }
        }

        int Players => _two ? 2 : 1;

        // ------------------------------------------------------------------------------------------------ who's there, their hands

        void See(float dt)
        {
            var motion = MotionSystem.Instance;
            var tracker = motion != null ? motion.Tracker : null;
            _slots.Locked = _two && _state != State.Title;
            if (tracker != null) _slots.Update(tracker.Bodies);
            if (_two) AndroidMotionService.SetPeople(2, BoxGraphics.Current.TwoPlayerRuns);
            else AndroidMotionService.SetPeople(1, keep: motion != null && motion.ActiveBody != null ? motion.ActiveBody.ServiceTrack : 0);
            double now = Time.unscaledTimeAsDouble;
            for (int k = 0; k < 2; k++)
            {
                var p = _players[k];
                p.CastAge += dt;
                if (k >= Players) { p.Held = false; p.Trail.Clear(); p.TrailAt.Clear(); continue; }
                if (Autopilot) { Follow(p, k, dt); continue; }
                p.Wand.Width = _stage.Width;
                p.Wand.Middle = !_two ? 0.5f : k == 0 ? 0.35f : 0.65f;
                _reads.Clear();
                Body body = !_two ? (motion != null ? motion.ActiveBody : null) : _slots[k].Body;
                if (body != p.Body) { p.Body = body; p.Reset(); }
                if (body != null && body.IsTracking) Sample(p, body, now);
                else if (k == 0 && Keys) MouseSample(p, now);
                p.Wand.Update(now, Mathf.Max(1e-4f, Time.unscaledDeltaTime));
                p.Held = p.Wand.Held;
                p.At = p.Wand.At;
                p.Speed = p.Wand.Velocity;
                foreach (var (hand, read) in _reads) Drew(k, hand, read);
                Follow(p, k, dt);
            }
        }

        bool Keys => _input == null || _input.UsingKeyboard || PlayerGate.State(_input) == GateState.NoService;

        /// <summary>A new camera sample: both hands round the smooth shoulders in smooth torso lengths; the wrist carried on a little along the arm (<see cref="Body.HandPoint"/>).</summary>
        void Sample(Player p, Body body, double now)
        {
            if (body.SampleTime == p.Last) return;
            p.Last = body.SampleTime;
            p.Unit = p.Unit <= 0f ? body.TorsoLength : Mathf.Lerp(p.Unit, body.TorsoLength, 0.1f);
            float unit = Mathf.Max(1e-4f, p.Unit);
            var mid = (Vector2)body.ShoulderCenter;
            var v = body.Visibility;
            var left = (body.HandPoint(body.Raw, Joint.LeftShoulder, Joint.LeftWrist) - mid) / unit;
            var right = (body.HandPoint(body.Raw, Joint.RightShoulder, Joint.RightWrist) - mid) / unit;
            float nose = v[(int)Joint.Nose] >= 0.3f ? (body.Raw[(int)Joint.Nose].y - mid.y) / unit : 0.5f;
            p.Wand.Sample(body.SampleTime, now, left, v[(int)Joint.LeftWrist], right, v[(int)Joint.RightWrist], nose, _reads);
        }

        /// <summary>Without a camera the mouse is the right hand.</summary>
        void MouseSample(Player p, double now)
        {
            var mouse = Mouse.current;
            if (mouse == null || now - p.Last < 1.0 / 40) return;
            p.Last = now;
            var px = GameHud.FromScreen(mouse.position.ReadValue());
            var at = new Vector2((px.x - _stage.Width * 0.5f) / Wand.PxPerTorso + 0.32f, (Wand.ShouldersAt - px.y) / Wand.PxPerTorso);
            at.y = Mathf.Max(at.y, -0.64f);
            p.Wand.Sample(now, now, new Vector2(-0.35f, -1.05f), 0.9f, at, 0.95f, 0.5f, _reads);
        }

        /// <summary>A sign was read from a hand.</summary>
        void Drew(int k, int hand, SignRead read)
        {
            Read++;
            if (_state != State.Playing || _paused) return;
            var p = _players[k];
            var pts = new Vector2[read.Points.Length];
            for (int i = 0; i < pts.Length; i++) pts[i] = p.Wand.ToScreen(hand, read.Points[i]);
            int hit = _night.Cast(read.Sign, k);
            if (hit > 0) Shows(k, read.Sign, pts);
            Debug.Log($"[Zana] {k + 1} drew {read.Sign}: {hit} hit");
            Cast?.Invoke(k, read.Sign, hit);
        }

        void Shows(int k, Sign sign, Vector2[] pts)
        {
            var p = _players[k];
            p.Drawn = pts;
            p.DrawnIn = ZanaSheet.Colours[(int)sign];
            p.CastAge = 0f;
        }

        /// <summary>The wand's trail, and how it leans.</summary>
        void Follow(Player p, int k, float dt)
        {
            p.Show = Mathf.MoveTowards(p.Show, p.Held && _state != State.Won ? 1f : 0f, dt * 6f);
            p.Tilt = Mathf.Lerp(p.Tilt, Mathf.Clamp(p.Speed.x * 0.016f, -30f, 30f), 1f - Mathf.Exp(-dt / 0.07f));
            float now = Time.unscaledTime;
            if (p.Held) { p.Trail.Add(p.At); p.TrailAt.Add(now); }
            int old = 0;
            while (old < p.TrailAt.Count && (now - p.TrailAt[old] > 0.42f || p.TrailAt.Count - old > 60)) old++;
            if (old > 0) { p.Trail.RemoveRange(0, old); p.TrailAt.RemoveRange(0, old); }
            float speed = p.Speed.magnitude;
            p.Shed += p.Held ? speed * dt : 0f;
            if (p.Shed > 70f) { p.Shed = 0f; _fx.Shed(p.At, p.Speed, Lights[k]); }
        }

        // ------------------------------------------------------------------------------------------------ the title, ready to go

        void Choose()
        {
            bool up = RemoteInput.Up, down = RemoteInput.Down, left = RemoteInput.Left, right = RemoteInput.Right;
            if (left && _number > 1 || right && _number < _progress.Open) { _number += right ? 1 : -1; _changed = 0f; GameAudio.Sfx("ui_move", 0.5f); }
            if (!up && !down) return;
            _two = !_two;
            _progress.Two = _two;
            Save();
            GameAudio.Sfx("ui_select", 0.5f);
        }

        bool StartPressed() => _two && !Keys ? _slots[0].HandsUp || _slots[1].HandsUp || RemoteInput.Confirm : _input != null && PlayerGate.StartPressed(_input) || RemoteInput.Confirm;

        bool ReadyToGo()
        {
            if (!_two) return StartPressed();
            if (Keys) return RemoteInput.Confirm;
            if (_slots[0].Ready && _slots[1].Ready || RemoteInput.Confirm && _slots.BothCanPlay) return true;
            // one with raised hands and nobody else for a while: alone
            int one = _slots[0].Ready ? 0 : _slots[1].Ready ? 1 : -1;
            if (one < 0 || _slots.Present >= 2) { _readySince = -1f; return false; }
            if (_readySince < 0f) _readySince = Time.time;
            if (Time.time - _readySince < 4f) return false;
            MotionSystem.Instance?.Tracker.SetActive(_slots[one].Body);
            _two = false;
            return true;
        }

        bool SeenBoth()
        {
            for (int k = 0; k < 2; k++) if (!_slots[k].SeenWithin(0.7f) || !_slots[k].Calibrated) return Keys;
            return true;
        }

        // ------------------------------------------------------------------------------------------------ it plays itself

        void Pilot(int k, float dt)
        {
            var p = _players[k];
            p.Pilot ??= NightPilot.Good.With(17 + k * 5 + _number);
            p.Pilot.Player = k;
            int was = p.Pilot.For;
            var sign = p.Pilot.Sign;
            float drawn = p.Pilot.Drawn;
            bool did = p.Pilot.Step(_night, dt);
            // where it draws: beside the one it means
            var who = _night.Find(p.Pilot.For);
            float w = _stage.Width;
            var rest = new Vector2(w * (k == 0 ? 0.42f : 0.60f), 560f);
            var mid = who != null ? Vector2.Lerp(_stage.Px(who.At + Vector3.up * 0.9f), new Vector2(w * 0.5f, 480f), 0.45f) : rest;
            float size = 250f;
            var to = p.Pilot.For != 0 ? mid + SignShapes.At(p.Pilot.Sign, p.Pilot.Drawn) * size : _night.Firefly != null ? FireflyPx() : rest + new Vector2(60f * Mathf.Sin(_now), 30f * Mathf.Cos(_now * 1.3f));
            var at = Vector2.Lerp(p.At, to, 1f - Mathf.Exp(-dt / (p.Pilot.Drawn > 0.02f ? 0.02f : 0.09f)));
            p.Speed = dt > 0f ? (at - p.At) / dt : Vector2.zero;
            if (p.At == Vector2.zero) p.Speed = Vector2.zero;
            p.At = at;
            p.Held = true;
            if (!did || was == 0 || drawn < 0.3f) return;
            var pts = new Vector2[24];
            for (int i = 0; i < pts.Length; i++) pts[i] = at - SignShapes.At(sign, 1f) * size + SignShapes.At(sign, i / 23f) * size;
            Shows(k, sign, pts);
        }

        // ------------------------------------------------------------------------------------------------ the box

        float _busyAt;

        /// <summary>60 pictures a second while somebody plays or stands there, 30 with nobody, 10 after half a minute.</summary>
        void KeepPace()
        {
            if (!Application.isMobilePlatform || PerfSwitches.Get("fps") != "") return;
            BoxGraphics.FpsSetElsewhere = true;
            float now = Time.unscaledTime;
            bool there = _input != null && _input.HasPlayer || Keyboard.current != null && Keyboard.current.anyKey.isPressed || _state == State.Playing && !_paused || Autopilot;
            if (there) _busyAt = now;
            int fps = now - _busyAt < 3f ? 60 : now - _busyAt < 30f ? 30 : 10;
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }

        bool _measured;

        /// <summary>PerfLab: autoplay=1 the game plays itself (night=, mode=together).</summary>
        void Measured()
        {
            bool auto = PerfSwitches.Get("autoplay") == "1";
            if (auto && !_measured) { _measured = Autopilot = true; }
            else if (!auto && _measured) _measured = Autopilot = false;
        }
    }
}
