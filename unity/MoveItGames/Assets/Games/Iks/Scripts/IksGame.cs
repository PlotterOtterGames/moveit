using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MoveIt.Games.Paint;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoveIt.Games.Iks
{
    /// <summary>
    /// Iks!: a photo booth for two, and the living paintbrush of Pikturo! paints wet Xs over the picture they see themselves in. Three lamps, a flash: whoever
    /// touches an X in the photo is splattered, and the paint stays on them. A green O is to be touched: a golden photo counts twice and washes a splat off.
    /// Ten photos, the cleaner one wins; the same after ten: the next photos decide. Always two players: one alone can't begin.
    ///
    /// (2026-12-25, the user: "a new game: something like wooshi, to dodge the Xs. add our own twist and adapt for our system", then "this game should only be 2
    /// player": the endless run alone, its three lives and its record are gone.) What is ours: the photo decides,
    /// judged on exactly the picture that was on the screen (<see cref="PoseTrack"/>: the camera's delay costs nobody anything); every page is made round a way to
    /// stand this body can do (<see cref="PageMaker"/>), so a child plays the same game as a grown-up; the paint sticks to the body; the Os; the paintbrush. The
    /// photos are kept in the game's memory only while one plays.
    /// </summary>
    public sealed partial class IksGame : MonoBehaviour
    {
        public enum State { Title, Playing, Results }

        [SerializeField] Camera cam;
        [SerializeField] IksKit kit = new IksKit();

        static readonly PlayArea Area = new PlayArea(BodyPart.Hips, side: 0.35f, above: 0.35f);
        const int Players = IksRun.Players;

        State _state;
        float _time, _speedUp = 1f;
        bool _paused;
        BodyInput _input;
        MotionSystem _motion;
        MotionDebugOverlay _skeleton;
        bool _skeletonWas;
        readonly PlayerSlots _slots = new PlayerSlots { Area = Area };
        readonly IksPlayer[] _players = { new IksPlayer(0), new IksPlayer(1) };
        readonly List<Capsule> _caps = new List<Capsule>(24);
        IksRun _run;
        PageMaker _maker;
        Task<Page> _making;
        IksMirror _mirror;
        float _go;

        // ---- tests and measurements
        /// <summary>The game plays itself (<see cref="IksPilot"/>): a grown-up and a child.</summary>
        public static bool Autopilot;
        /// <summary>The seed of the next run (0: chance).</summary>
        public static int Seed;
        public State Now => _state;
        public IksRun Run => _run;
        public bool Paused => _paused;
        public IksMirror Mirror => _mirror;
        public IksPlayer PlayerOf(int k) => _players[k];
        public float SpeedUp { set => _speedUp = value; }
        /// <summary>A photo was judged: the page, each player's body in it, what it showed.</summary>
        public event Action<Page, Figure[], Verdict[]> Judged;
        /// <summary>Photos that couldn't be judged and were taken again.</summary>
        public int Again { get; private set; }
        /// <summary>When the last photo was taken (the camera's time, seconds).</summary>
        public double PhotoAt { get; private set; }

        void Start()
        {
            useGUILayout = false;
            _input = BodyInput.Instance != null ? BodyInput.Instance : FindAnyObjectByType<BodyInput>();
            if (cam == null) cam = Camera.main;
            _motion = MotionSystem.Instance;
            if (_motion != null)
            {
                _motion.PacketReceived += OnPacket;
                // one sees oneself: no skeleton in the corner
                _skeleton = _motion.GetComponentInChildren<MotionDebugOverlay>(true);
                if (_skeleton != null) { _skeletonWas = _skeleton.enabled; _skeleton.enabled = false; }
            }
            foreach (string s in Sounds) _sounds.Add(Resources.LoadAsync<AudioClip>("Sfx/" + s));     // (a sound loaded when it is first played holds that picture up on the box)
            MakeScene();
            _mirror.Show(true);
            PlayerGate.Use(_input, Area);
            GameAudio.PlayMusic("iks", 0.8f);
            Go(State.Title);
        }

        static readonly string[] Sounds = { "iks_stroke_1", "iks_stroke_2", "iks_stroke_3", "iks_ring", "iks_lamp", "iks_shutter", "iks_splat", "iks_clean", "iks_gold", "iks_touch", "iks_squelch", "iks_slide", "iks_over", "iks_begin", "ui_move", "ui_select" };
        readonly List<ResourceRequest> _sounds = new List<ResourceRequest>();

        void OnDestroy()
        {
            if (_motion != null) _motion.PacketReceived -= OnPacket;
            if (_skeleton != null) _skeleton.enabled = _skeletonWas;
            BoxGraphics.FpsSetElsewhere = false;
            if (_measured) Autopilot = false;
            DropScene();
        }

        void Go(State s)
        {
            _state = s;
            _time = 0f;
            _slots.ClearReady();
            Debug.Log($"[Iks] {s}");
        }

        /// <summary>No camera service (a computer without one), or the game plays itself: the bodies are made up.</summary>
        bool MadeUp => Autopilot || _input == null || PlayerGate.State(_input) == GateState.NoService;
        /// <summary>The keys stand in for the first player (the second then plays by itself).</summary>
        bool Keyed(int k) => !Autopilot && k == 0;

        void Begin()
        {
            int seed = Seed != 0 ? Seed : UnityEngine.Random.Range(1, 100000);
            _run = new IksRun(seed);
            _maker = new PageMaker(seed * 31 + 7);
            _making = null;
            _paused = false;
            _close[0] = _close[1] = false;
            _tight = 0f;
            Again = 0;
            for (int k = 0; k < 2; k++)
            {
                var p = _players[k];
                p.Last = Move.None;
                p.Pilot = !MadeUp ? null : k == 0 ? IksPilot.Good(seed) : IksPilot.Child(seed + 17);
                p.Way = Stance.Rest;
                if (p.Pilot == null) continue;
                p.Build = p.Pilot.Build.Copy();
                p.Unit = k == 0 ? 0.19f : 0.155f;
                p.Floor = new Vector2(k == 0 ? 0.40f : 0.93f, 0.06f);
            }
            _slots.Recenter();
            ClearPhotos();
            GameAudio.Sfx("iks_begin", 0.7f, 1f, 0f);
            _go = 0.9f;                       // (both hands are up: a moment to take them down)
            Go(State.Playing);
        }

        // ------------------------------------------------------------------------------------------------ a frame

        void Update()
        {
            KeepPace();
            if (GameNavigation.HandleCommonKeys(_state == State.Playing)) return;
            Measured();
            float real = Mathf.Min(Time.deltaTime, 0.1f), dt = real * _speedUp;
            _time += real;
            bool still = _state == State.Playing && _run != null && (_run.Now is IksRun.Stage.Painting or IksRun.Stage.Lamps or IksRun.Stage.Flash || _making != null);
            _mirror.Tick(_players, Players, still, _state != State.Title || Anybody, real);
            See(dt);
            switch (_state)
            {
                case State.Title:
                    if (Autopilot && _time > 1f || StartPressed()) Begin();
                    break;
                case State.Playing:
                    Play(dt);
                    break;
                case State.Results:
                    if (_time > 2.4f && (Autopilot && _time > 7f || StartPressed())) Begin();
                    else if (_time > 60f) { Go(State.Title); ClearPhotos(); }
                    break;
            }
            Draw(dt, real);
        }

        void Play(float dt)
        {
            _paused = !MadeUp && !(Here(0) && Here(1));
            if (_paused) return;
            if (_run.Now == IksRun.Stage.Ready) NextPage(dt);
            else if (_run.Now == IksRun.Stage.Flash) Photo(dt);
            var was = _run.Now;
            int lamps = _run.Lamps;
            _run.Step(dt);
            if (_run.Now == IksRun.Stage.Lamps && _run.Lamps > lamps) Lamp(_run.Lamps);
            if (_run.Now == was) return;
            if (_run.Now == IksRun.Stage.Flash) Flash();
            else if (_run.Now == IksRun.Stage.Over)
            {
                Debug.Log($"[Iks] Over: {_run.Number} photos, {Score(0)} : {Score(1)}, golden {_run.Who[0].Golden} : {_run.Who[1].Golden}, {Again} taken again");
                Album();
                Go(State.Results);
            }
        }

        public int Score(int k) => _run == null ? 0 : _run.Who[k].Points;

        // ------------------------------------------------------------------------------------------------ pages and photos

        /// <summary>Who doesn't fit into the picture, and how long this run has waited for that.</summary>
        readonly bool[] _close = new bool[2];
        float _tight;
        bool Close => _close[0] || _close[1];

        void NextPage(float dt)
        {
            if (Close) _tight += dt;
            if (_go > 0f) { _go -= dt; return; }
            if (_making == null)
            {
                var room = _mirror.Room;
                var who = new Stander[Players];
                for (int k = 0; k < Players; k++)
                {
                    var p = _players[k];
                    if (p.Pilot != null)
                    {
                        // (it stays where it ended up)
                        p.Floor.x += (Keyed(k) ? p.Way.X : p.Pilot.Settle()) * p.Unit;
                        p.Way.X = 0f;
                        if (Keyed(k)) _keys.X = 0f;
                    }
                    // each their half
                    float mid = Mathf.Clamp((XOf(_players[0]) + XOf(_players[1])) * 0.5f, room.xMin + 0.35f * room.width, room.xMax - 0.35f * room.width);
                    who[k] = p.Stand(k == 0 ? Rect.MinMaxRect(room.xMin, room.yMin, mid - 0.01f, room.yMax) : Rect.MinMaxRect(mid + 0.01f, room.yMin, room.xMax, room.yMax));
                    _run.Fit(k, who[k]);
                }
                var wish = _run.Wish();
                var maker = _maker;
                _making = Task.Run(() => maker.Make(wish, who));
                return;
            }
            if (!_making.IsCompleted) return;
            if (_making.IsFaulted || _making.IsCanceled)
            {
                Debug.LogException(_making.Exception);
                _maker = new PageMaker(Environment.TickCount);
                _making = null;
                return;
            }
            var page = _making.Result;
            _making = null;
            // somebody right before the camera: they are asked to go back a little first (not for ever: a room may be that small)
            if (!MadeUp && (page.Cramped[0] || page.Cramped[1]) && _tight < 6f)
            {
                for (int k = 0; k < 2; k++) _close[k] = page.Cramped[k];
                _go = 0.4f;
                return;
            }
            _close[0] = _close[1] = false;
            for (int k = 0; k < Players; k++) _players[k].Last = page.Move[k];
            _run.Begin(page);
            Paints(page);
            Debug.Log($"[Iks] Page {_run.Number + 1}: {page.Marks.Count} marks, {page.Move[0]} / {page.Move[1]}, free {page.Free[0]:0.00} / {page.Free[1]:0.00}, strength {_run.Who[0].Strength:0.00} / {_run.Who[1].Strength:0.00}, {page.Flash:0.0} s");
        }

        static float XOf(IksPlayer p) => p.Pilot != null ? p.Floor.x : p.Body != null ? p.Body.HipCenter.x : 0f;

        readonly Figure[] _inPhoto = { new Figure(), new Figure() };
        readonly Verdict[] _verdicts = new Verdict[2];
        double _flashAt, _chosen;

        /// <summary>The flash: what is on the screen now is the photo. The poses that go with it come a moment later.</summary>
        void Flash()
        {
            _white = 1f;
            GameAudio.Sfx("iks_shutter", 0.9f, 1f, 0f);
            _flashAt = _mirror.ShownAt;
            _chosen = 0;
            _mirror.Hold = _flashAt;
        }

        void Photo(float dt)
        {
            float t = _run.Since;
            bool jump = _run.Page.Jump;
            if (!MadeUp)
            {
                if (_flashAt <= 0)   // (poses without a picture: judged on where they are now)
                {
                    double newest = 0;
                    for (int k = 0; k < Players; k++) newest = Math.Max(newest, _players[k].Track.Newest);
                    _flashAt = newest;
                }
                if (_chosen <= 0)
                {
                    float need = jump ? 0.32f : 0.030f;
                    bool there = true;
                    for (int k = 0; k < Players; k++) there &= _players[k].Track.Newest >= _flashAt + need;
                    if (!there && t < (jump ? 0.75f : 0.35f)) return;
                    _chosen = _flashAt;
                    if (jump)
                    {
                        // a jump is photographed at its top (two players: between theirs)
                        _chosen = 0;
                        for (int k = 0; k < Players; k++) _chosen += _players[k].Track.Highest(_flashAt - 0.12, _flashAt + 0.32) / Players;
                    }
                    _mirror.Hold = _chosen;
                    return;            // (the picture of that moment is on the screen from the next frame on)
                }
            }
            double when = _mirror.ShownAt > 0 && !MadeUp && Math.Abs(_mirror.ShownAt - _chosen) < 0.15 ? _mirror.ShownAt : _chosen;
            PhotoAt = when;
            bool all = true;
            for (int k = 0; k < Players; k++)
            {
                var p = _players[k];
                if (p.Pilot != null) p.Way.Place(p.Build, p.Floor, p.Unit, _inPhoto[k]);
                else all &= p.See(when, _inPhoto[k]);
            }
            _mirror.Hold = 0;
            if (!all)
            {
                Again++;
                _run.Again();
                return;
            }
            var seen = new Verdict[Players];
            for (int k = 0; k < Players; k++) seen[k] = _verdicts[k] = IksRun.See(_run.Page, k, _inPhoto[k], _run.Who[k].Strength, _caps);
            Taken(seen);                        // (with the paint that was on them before)
            _run.Judge(seen);
            Judged?.Invoke(_run.Page, _inPhoto, seen);
            Told(seen);
        }

        // ------------------------------------------------------------------------------------------------ who's there

        bool Anybody => _slots.Present > 0;

        void OnPacket(MotionPacket _)
        {
            for (int k = 0; k < Players; k++)
            {
                var p = _players[k];
                if (p.Pilot == null && p.Body != null && p.Body.IsTracking) p.Sample(p.Body);
            }
        }

        void See(float dt)
        {
            var tracker = _motion != null ? _motion.Tracker : null;
            _slots.Locked = _state == State.Playing;
            if (tracker != null) _slots.Update(tracker.Bodies);
            if (_input != null && !MadeUp) _input.PreferBody();
            AndroidMotionService.SetPeople(2, BoxGraphics.Current.TwoPlayerRuns);
            for (int k = 0; k < Players; k++)
            {
                var p = _players[k];
                if (p.Pilot != null)
                {
                    if (Keyed(k)) Keys(p, dt);
                    else if (_run != null && _state == State.Playing)
                    {
                        p.Pilot.Step(_run.Page, k, _run.At, _run.Now is IksRun.Stage.Shown or IksRun.Stage.Ready, dt);
                        p.Way = p.Pilot.Now;
                    }
                    p.Way.Place(p.Build, p.Floor, p.Unit, p.Live);
                    p.Seen = true;
                    continue;
                }
                var body = _slots[k].Body;
                if (body != p.Body)
                {
                    p.Body = body;
                    p.Reset();
                    if (k == 0 && _state == State.Title) _mirror.Forget();
                }
                if (body != null && body.IsTracking) p.Sample(body);
                p.Seen = p.See(_mirror.ShownAt, p.Live);
                if (p.Seen) p.Build.Learn(p.Live, dt);
            }
        }

        Stance _keys = Stance.Rest;

        /// <summary>Without a camera the keys stand in for the body: arrows a step, up the arms, down a squat, A D lean, W arms wide, space a jump.</summary>
        void Keys(IksPlayer p, float dt)
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            var to = Stance.Rest;
            to.X = _keys.X + ((kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.leftArrowKey.isPressed ? 1f : 0f)) * dt * 2.6f;
            to.X = Mathf.Clamp(to.X, -2.2f, 2.2f);
            if (kb.upArrowKey.isPressed) to.ArmL = to.ArmR = 170f;
            if (kb.wKey.isPressed) { to.ArmL = to.ArmR = 90f; to.BendL = to.BendR = 0f; }
            if (kb.downArrowKey.isPressed) to.Crouch = 0.85f;
            if (kb.aKey.isPressed) to.Lean = -26f;
            if (kb.dKey.isPressed) to.Lean = 26f;
            if (kb.spaceKey.isPressed) to.Air = 0.55f;
            float x = to.X;
            _keys = Stance.Lerp(_keys, to, 1f - Mathf.Exp(-dt / 0.09f));
            _keys.X = x;
            p.Way = _keys;
        }

        /// <summary>That player is in the picture, now or a moment ago.</summary>
        bool Here(int k) => _slots[k].SeenWithin(0.7f) && _slots[k].Calibrated;

        // ------------------------------------------------------------------------------------------------ ready to go

        /// <summary>Both have raised their hands, or OK once both can play. One alone can't begin.</summary>
        bool StartPressed() => MadeUp ? RemoteInput.Confirm : _slots[0].Ready && _slots[1].Ready || RemoteInput.Confirm && _slots.BothCanPlay;

        // ------------------------------------------------------------------------------------------------ the box

        float _busyAt;

        /// <summary>30 pictures a second (the camera's own), 10 after half a minute with nobody there.</summary>
        void KeepPace()
        {
            if (!Application.isMobilePlatform || PerfSwitches.Get("fps") != "") return;
            BoxGraphics.FpsSetElsewhere = true;
            float now = Time.unscaledTime;
            if (Anybody || Autopilot || Keyboard.current != null && Keyboard.current.anyKey.isPressed || _state == State.Playing && !_paused || _state == State.Title && _time < 12f) _busyAt = now;
            int fps = now - _busyAt < 30f ? 30 : 10;
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }

        bool _measured;

        /// <summary>PerfLab: autoplay=1 the game plays itself.</summary>
        void Measured()
        {
            bool auto = PerfSwitches.Get("autoplay") == "1";
            if (auto && !_measured) _measured = Autopilot = true;
            else if (!auto && _measured) _measured = Autopilot = false;
        }
    }
}
