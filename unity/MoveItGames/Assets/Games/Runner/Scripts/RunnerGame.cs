using System.Collections.Generic;
using System.Globalization;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoveIt.Games.Runner
{
    /// <summary>
    /// Vrapo!: Dino runs through his valley. Step to a side to change lanes, jump over wood, duck under what's held high, go round what's big and
    /// round. The metres count. Eggs are what saves him: bump into something with eggs and they fly off instead of the run being over (Sonic's
    /// rings: a run ends at the second mistake in a row, never at a single picture the camera got wrong).
    ///
    /// Rebuilt on 2026-12-23 (the user: models with defects, slow, jumping not responsive, too much text). The moves are read from the push-off
    /// (<see cref="RunnerReader"/>), the jump is up at once (<see cref="RunnerRules"/>), a touch waits a moment for the camera
    /// (<see cref="RunnerRules.TouchHold"/>), Dino mirrors the body all the time, and the screen shows pictures and two numbers.
    /// </summary>
    public sealed class RunnerGame : MonoBehaviour
    {
        enum State { Waiting, Countdown, Running, Down, Results }

        sealed class Item
        {
            public Spawn Spawn;
            public Transform Root;
            public bool Done;           // passed, picked up or bumped away
        }

        [SerializeField] RunnerPlayer player;
        [SerializeField] Camera cam;
        [SerializeField] RunnerFx fx;
        [SerializeField] RunnerArt art = new RunnerArt();

        const float CountEach = 0.8f, CountSeconds = CountEach * 3f, DownSeconds = 1.25f, AgainAfter = 1.5f, ResumeSeconds = 1.1f;
        const float GateLeast = 60f;                    // a best shorter than this gets no gate
        const string BestKey = "runner.metres";

        State _state;
        float _time;                                    // since the state began
        float _runTime, _speed, _distance, _slow = 1f, _safe, _hold, _resume, _back;
        int _eggs, _best, _eggStreak;
        float _lastEgg = -10f;
        bool _paused, _record, _gatePassed;
        Item _touched;
        readonly bool[] _knows = new bool[3];           // the moves done once this run: no picture any more

        RunnerTrack _track;
        RunnerWorld _world;
        RunnerCamera _camera;
        RunnerHud _hud;
        BodyInput _body;
        RunnerInput _input;
        Transform _gate;
        readonly List<Spawn> _new = new List<Spawn>(), _ahead = new List<Spawn>();
        readonly List<Item> _items = new List<Item>();
        readonly Dictionary<Piece, Stack<Item>> _pool = new Dictionary<Piece, Stack<Item>>();

        // ---- tests and measurements
        /// <summary>The light of this many metres (under 0: the run's own).</summary>
        public static float TestMetres = -1f;
        /// <summary>Nothing stops the run.</summary>
        public static bool Invincible;
        /// <summary>The game plays itself (<see cref="RunnerPilot"/>).</summary>
        public static bool Autopilot;
        public string Phase => _state.ToString();
        public RunnerPlayer Player => player;
        public RunnerInput Moves => _input;
        public float Distance => _distance;
        public float Speed => _speed;
        public int Eggs => _eggs;
        public int Bumps { get; private set; }
        /// <summary>Bumps the camera's news still took back (a jump that arrived in the moment of the touch).</summary>
        public int Saves { get; private set; }
        public bool NewBest => _record;
        public void TestStart() { if (_state is State.Waiting or State.Results) Begin(); }
        public void TestEggs(int eggs) => _eggs = eggs;

        /// <summary>The knees seen, room for a step to each side and for a jump over the head.</summary>
        static readonly PlayArea Area = new PlayArea(BodyPart.Knees, side: 0.8f, above: 0.3f);

        void Start()
        {
            _body = BodyInput.Instance != null ? BodyInput.Instance : FindAnyObjectByType<BodyInput>();
            PlayerGate.Use(_body, Area);
            _input = new RunnerInput(_body);
            if (cam == null) cam = Camera.main;
            _world = RunnerWorld.Create(art, transform);
            _camera = new RunnerCamera(cam);
            _hud = new RunnerHud(art.sheet);
            _gate = _world.Make("Gate", transform);
            fx.Setup(cam);
            player.Footstep += at => { if (_state == State.Running && _speed > 4f) GameAudio.Sfx("step", 0.18f, 1f, 0.12f); };
            player.TookOff += fx.TakeOff;
            player.Landed += at => { fx.Land(at); if (_state == State.Running) _camera.Shake(0.22f); };
            player.LaneChanged += fx.Aside;
            // the skeleton in the corner is for finding a camera's place, not for this game: Dino is the mirror
            if (MotionSystem.Instance != null)
            {
                _mirror = MotionSystem.Instance.GetComponentInChildren<MotionDebugOverlay>(true);
                if (_mirror != null) { _mirrorWas = _mirror.enabled; _mirror.enabled = false; }
            }
            Fresh();
            Go(State.Waiting);
        }

        MotionDebugOverlay _mirror;
        bool _mirrorWas;

        void OnDestroy()
        {
            _hud?.Dispose();
            if (_mirror != null) _mirror.enabled = _mirrorWas;
            BoxGraphics.FpsSetElsewhere = false;
            if (_measured) Invincible = Autopilot = false;
        }

        bool _measured;

        // ---- the clock

        void Update()
        {
            KeepPace();
            if (GameNavigation.HandleCommonKeys(_state is State.Countdown or State.Running or State.Down)) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            _time += dt;
            Measured();
            _input.Read();
            if (Autopilot && _state == State.Running) Fly();
            float ground = 0f;          // how fast the ground goes by
            switch (_state)
            {
                case State.Waiting:
                    // he does what the player does, on the spot: that's how one finds out what one can do
                    player.Tick(dt, _input, running: false);
                    if (PlayerGate.StartPressed(_body)) Begin();
                    break;
                case State.Countdown:
                    int was = Mathf.FloorToInt((_time - dt) / CountEach), now = Mathf.FloorToInt(_time / CountEach);
                    if (now != was && now < 3) GameAudio.Sfx("count", vary: 0f);
                    if (_time >= CountSeconds) { _input.Begin(); Go(State.Running); }
                    break;
                case State.Running:
                    bool away = !Autopilot && PlayerGate.ShouldPause(_body);
                    if (away && !_paused) _input.Forget();
                    if (!away && _paused) { _resume = ResumeSeconds; _input.Begin(); GameAudio.Sfx("count", vary: 0f); }
                    _paused = away;
                    if (_paused) break;
                    if (_resume > 0f)
                    {
                        // back again: a moment to stand, then on, and nothing hits him right away
                        _resume -= dt;
                        if (_resume <= 0f) { _input.Begin(); _safe = Mathf.Max(_safe, 1.2f); }
                        break;
                    }
                    ground = Run(dt);
                    break;
                case State.Down:
                    // thrown back a step from what he ran into
                    if (_back > 0f)
                    {
                        float b = Mathf.Min(_back, Mathf.Max(0.01f, _back * 8f * dt));
                        _back -= b;
                        _distance -= b;
                    }
                    if (_time >= DownSeconds) Go(State.Results);
                    break;
                case State.Results:
                    if (_time > AgainAfter && PlayerGate.StartPressed(_body)) Begin();
                    break;
            }
            _camera.Tick(dt, player.Shown, _state == State.Running ? Mathf.InverseLerp(RunnerRules.StartSpeed, RunnerRules.MaxSpeed, _speed) : 0f, _input.Lane * RunnerRules.LaneWidth - player.X);
            _world.Go(_distance);
            _world.Light(TestMetres >= 0f ? TestMetres : _distance);
            Place();
            if (player.IsSliding && ground > 0f) fx.Slide(player.Shown, dt);
            fx.Tick(dt, ground, _world);
            _hud.Step(dt);
            _world.Draw(dt);
        }

        float Run(float dt)
        {
            _safe -= dt;
            _slow = Mathf.MoveTowards(_slow, 1f, dt / RunnerRules.TripRecovers * (1f - RunnerRules.TripSlows));
            float move = 0f;
            if (_hold > 0f)
            {
                // he touches something: the world stands still; what the camera says now may still save him
                player.Tick(dt, _input);
                if (!Touching(_touched)) { Saves++; _hold = 0f; _touched.Done = true; Learn(_touched.Spawn.Rule); Debug.Log($"[Runner] saved by the camera's news: {_touched.Spawn.Piece}"); }
                else if ((_hold -= dt) <= 0f) { Bump(_touched); return 0f; }
            }
            else
            {
                _runTime += dt;
                _speed = RunnerRules.SpeedAt(_runTime) * _slow;
                move = _speed * dt;
                _distance += move;
                player.RunSpeed = _speed;
                player.Tick(dt, _input);
                Course();
                Touch();
            }
            if (!_gatePassed && _best >= GateLeast && _distance > _best)
            {
                _gatePassed = true;
                _hud.BumpMetres();
                fx.Record(new Vector3(player.X, 2.6f, 2.5f));
                GameAudio.Sfx("record", 0.9f, 1f, 0f);
            }
            return move > 0f ? _speed : 0f;
        }

        void Fly()
        {
            _ahead.Clear();
            foreach (var i in _items) if (!i.Done) _ahead.Add(i.Spawn);
            var (lane, jump, duck) = RunnerPilot.Decide(_ahead, _distance, Mathf.Max(1f, _speed), _input.Lane);
            _input.Pilot(lane, jump && !player.InAir, duck);
        }

        // ---- states

        void Go(State s)
        {
            _state = s;
            _time = 0f;
            switch (s)
            {
                case State.Waiting:
                    player.Show(RunnerPlayer.Mood.Title);
                    _camera.Cut(RunnerCamera.Shot.Title, 0f);
                    GameAudio.PlayMusic("runner_title");
                    break;
                case State.Countdown:
                    player.Show(RunnerPlayer.Mood.Ready);
                    _camera.Cut(RunnerCamera.Shot.Run, 1.5f);
                    GameAudio.PlayMusic("runner", 0.5f);
                    GameAudio.Sfx("count", vary: 0f);
                    break;
                case State.Running:
                    GameAudio.Sfx("go", vary: 0f);
                    break;
                case State.Down:
                    player.Show(RunnerPlayer.Mood.Down);
                    player.Flash();
                    _back = 1.5f;
                    _camera.Shake(1f);
                    _camera.Cut(RunnerCamera.Shot.Down, 0.9f);
                    GameAudio.Sfx("crash", vary: 0f);
                    GameAudio.StopMusic(0.4f);
                    break;
                case State.Results:
                    int metres = Mathf.FloorToInt(_distance);
                    _record = metres > _best;
                    if (_record)
                    {
                        _best = metres;
                        if (PerfSwitches.Get("nosave") != "1")     // PerfLab: a scripted player's run is nobody's record
                        {
                            PlayerPrefs.SetInt(BestKey, _best);
                            PlayerPrefs.Save();
                        }
                        player.Show(RunnerPlayer.Mood.Dancing);
                        fx.Dizzy(false);
                        fx.Record(player.Shown + new Vector3(0f, 1.6f, 0f));
                    }
                    else fx.Dizzy(true, player.Shown + new Vector3(0f, 1.62f, 0.05f));
                    GameAudio.Jingle(_record ? "jingle_win" : "jingle_gameover");
                    Debug.Log($"[Runner] {metres} m, record {_record}, bumps {Bumps}, saves {Saves}");
                    break;
            }
            Debug.Log($"[Runner] {s}");
        }

        void Begin()
        {
            Fresh();
            Go(State.Countdown);
        }

        void Fresh()
        {
            foreach (var i in _items) Release(i);
            _items.Clear();
            fx.Clear();
            _hud.Clear();
            _distance = _runTime = _safe = _hold = _resume = _back = 0f;
            _speed = RunnerRules.StartSpeed;
            _slow = 1f;
            _eggs = _eggStreak = Bumps = Saves = 0;
            _paused = _record = _gatePassed = false;
            for (int i = 0; i < _knows.Length; i++) _knows[i] = false;
            _best = PlayerPrefs.GetInt(BestKey, 0);
            int seed = Random.Range(1, int.MaxValue);
            _world.Restart(seed);
            _track = new RunnerTrack(seed) { RoomForNeck = _world.RoomForNeck };
            player.ResetPlayer();
            Course();
        }

        // ---- the course

        void Course()
        {
            _new.Clear();
            _track.Fill(_distance + RunnerTrack.Ahead, _runTime, _speed, _new);
            foreach (var s in _new)
            {
                if (!_pool.TryGetValue(s.Piece, out var stack)) _pool[s.Piece] = stack = new Stack<Item>();
                var item = stack.Count > 0 ? stack.Pop() : new Item { Root = s.Rule == Rule.Egg ? null : _world.Make(s.Piece.ToString(), transform) };
                item.Spawn = s;
                item.Done = false;
                if (item.Root != null)
                {
                    item.Root.gameObject.SetActive(true);
                    // the long-neck stands on the side that has room
                    item.Root.localScale = new Vector3(s.Side > 0 ? -1f : 1f, 1f, 1f);
                }
                _items.Add(item);
            }
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                var item = _items[i];
                if (item.Spawn.At - _distance > -9f && !(item.Done && item.Root == null)) continue;
                Release(item);
                _items.RemoveAt(i);
            }
        }

        void Release(Item item)
        {
            if (item.Root != null) item.Root.gameObject.SetActive(false);
            if (!_pool.TryGetValue(item.Spawn.Piece, out var stack)) _pool[item.Spawn.Piece] = stack = new Stack<Item>();
            stack.Push(item);
        }

        void Place()
        {
            float t = Time.time;
            foreach (var item in _items)
            {
                var s = item.Spawn;
                float z = s.At - _distance, x = s.Lane * RunnerRules.LaneWidth;
                if (item.Root != null)
                {
                    // the horned one breathes
                    item.Root.localPosition = new Vector3(x, 0f, z);
                    if (s.Piece == Piece.Horned) item.Root.localScale = new Vector3(1f, 1f + 0.018f * Mathf.Sin(t * 2.1f + s.At), 1f);
                }
                else if (!item.Done && z > -8f)
                    _world.Egg(Matrix4x4.TRS(new Vector3(x, s.Height + 0.07f * Mathf.Sin(t * 3.4f + s.At * 0.5f), z), Quaternion.Euler(0f, 0f, 9f * Mathf.Sin(t * 2.3f + s.At * 0.5f)), Vector3.one * 1.12f));
            }
            // the best run so far stands in the valley as a gate
            bool gate = _best >= GateLeast && _state is State.Running or State.Down && _best - _distance is > -9f and < 150f && !_record;
            if (_gate.gameObject.activeSelf != gate) _gate.gameObject.SetActive(gate);
            if (gate) _gate.localPosition = new Vector3(0f, 0f, _best - _distance);
        }

        bool Touching(Item item) => RunnerRules.Touches(item.Spawn, _distance, player.X, player.FeetY, player.Top) && !Leaving(item.Spawn);

        /// <summary>He is on his way out of its lane already.</summary>
        bool Leaving(in Spawn s) => !s.Wide && _hold > 0f && Mathf.Abs(_input.Lane - s.Lane) >= 1;

        void Touch()
        {
            foreach (var item in _items)
            {
                if (item.Done) continue;
                var s = item.Spawn;
                if (s.Rule == Rule.Egg)
                {
                    if (RunnerRules.Picks(s, _distance, player.X, player.FeetY, player.Top)) Pick(item);
                    continue;
                }
                if (_distance > s.At + RunnerRules.SizeOf(s.Piece).To + RunnerRules.HalfDepth)
                {
                    item.Done = true;
                    if (s.Wide || Mathf.Abs(player.X - s.Lane * RunnerRules.LaneWidth) < 1f || s.Rule == Rule.Dodge) Learn(s.Rule);
                    continue;
                }
                if (Invincible || _safe > 0f || !RunnerRules.Touches(s, _distance, player.X, player.FeetY, player.Top)) continue;
                _touched = item;
                _hold = _input.ByCamera ? RunnerRules.TouchHold : 0.05f;
                return;
            }
        }

        void Learn(Rule rule) { if ((int)rule < _knows.Length) _knows[(int)rule] = true; }

        void Pick(Item item)
        {
            item.Done = true;
            _eggs++;
            // eggs in a row climb a scale
            _eggStreak = Time.time - _lastEgg < 0.8f ? _eggStreak + 1 : 0;
            _lastEgg = Time.time;
            GameAudio.Sfx($"egg_{Mathf.Min(_eggStreak, 7)}", vary: 0f);
            var at = new Vector3(item.Spawn.Lane * RunnerRules.LaneWidth, item.Spawn.Height, item.Spawn.At - _distance);
            fx.Egg(at);
            var p = cam.WorldToScreenPoint(at);
            if (p.z > 0f) _hud.FlyEgg(GameHud.FromScreen(p));
        }

        void Bump(Item item)
        {
            _hold = 0f;
            Bumps++;
            Debug.Log($"[Runner] bump: {item.Spawn.Piece} at {_distance:0} m, {_eggs} eggs, jumps read {_input.Reader.Jumps}, up {_input.Reader.Up:0.00}");
            var at = player.Shown + new Vector3(0f, 1f, 0.5f);
            fx.Bump(at, _eggs);
            if (_eggs <= 0) { Go(State.Down); return; }
            // the eggs saved him. What he ran into is gone in a puff, so that he never runs through it
            _eggs = 0;
            item.Done = true;
            if (item.Root != null) item.Root.gameObject.SetActive(false);
            fx.Poof(new Vector3(item.Spawn.Wide ? player.X : item.Spawn.Lane * RunnerRules.LaneWidth, 0f, item.Spawn.At - _distance), item.Spawn.Wide ? 3f : 1f);
            _safe = RunnerRules.SafeSeconds;
            _slow = RunnerRules.TripSlows;
            player.Trip();
            _camera.Shake(0.7f);
            GameAudio.Sfx("crash", 0.7f, 1.15f, 0f);
        }

        // ---- the screen

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            useGUILayout = false;
            if (PerfSwitches.Get("hud") == "0") return;
            float w = GameHud.Begin(), t = Time.unscaledTime;
            _hud.Begin(w);
            float left = Mathf.Max(420f, w * 0.29f);
            switch (_state)
            {
                case State.Waiting:
                    _hud.Title(_time, _best);
                    _hud.Gate(_body, left, 760f, t, 1.25f);
                    break;
                case State.Countdown:
                    _hud.Count(3 - Mathf.FloorToInt(_time / CountEach), Mathf.Repeat(_time, CountEach));
                    break;
                case State.Running:
                    _hud.Run(_eggs, Mathf.FloorToInt(_distance));
                    if (_paused) _hud.Gate(_body, w * 0.5f, 430f, t, 1.6f);
                    else if (_resume > 0f) _hud.Count(1, ResumeSeconds - _resume);
                    else { Show(); _hud.Edge(_body, t); }
                    break;
                case State.Down:
                    _hud.Run(_eggs, Mathf.FloorToInt(_distance), Mathf.Clamp01(1f - (_time - 0.7f) * 3f));
                    break;
                case State.Results:
                    _hud.Results(_time, Mathf.FloorToInt(_distance), _best, _record);
                    if (_time > AgainAfter) _hud.Gate(_body, left, 780f, t, 1.15f);
                    break;
            }
            _hud.Draw(GUI.matrix);
        }

        /// <summary>The picture of the move over the next thing in his way, until he has done it once.</summary>
        void Show()
        {
            Item next = null;
            foreach (var item in _items)
            {
                var s = item.Spawn;
                if (item.Done || s.Rule == Rule.Egg || s.At < _distance) continue;
                if (next == null || s.At < next.Spawn.At - 0.1f || s.At < next.Spawn.At + 0.1f && !s.Wide && s.Lane == _input.Lane) next = item;
            }
            if (next == null) return;
            var n = next.Spawn;
            float away = (n.At - _distance) / Mathf.Max(1f, _speed);
            if (_knows[(int)n.Rule] || away > 2.6f || away < 0.12f || !n.Wide && n.Lane != _input.Lane) return;
            if (n.Rule == Rule.Jump && player.InAir || n.Rule == Rule.Duck && player.IsSliding && away < 0.8f) return;     // he's doing it
            float z = n.At - _distance, x = n.Wide ? player.X : n.Lane * RunnerRules.LaneWidth;
            var p = cam.WorldToScreenPoint(new Vector3(x, RunnerRules.SizeOf(n.Piece).Top + 0.35f - RunnerWorld.Fall * z * z, z));
            if (p.z <= 0f) return;
            float size = Mathf.Clamp(20f / (z + 7f), 0.75f, 1.25f) * RunnerHud.Pop((2.6f - away) * 1.6f);
            var at = GameHud.FromScreen(p) - new Vector2(0f, RunnerSheet.Stand.H * 0.5f * size);
            at.y = Mathf.Max(at.y, 150f);
            _hud.Move(n.Rule, at, size, Time.unscaledTime, FreeSide(n) > 0);
        }

        int FreeSide(in Spawn s)
        {
            bool left = s.Lane > -1, right = s.Lane < 1;
            foreach (var o in _items)
                if (!o.Done && o.Spawn.Rule == Rule.Dodge && Mathf.Abs(o.Spawn.At - s.At) < 3f)
                {
                    if (o.Spawn.Lane == s.Lane - 1) left = false;
                    if (o.Spawn.Lane == s.Lane + 1) right = false;
                }
            if (left && right)      // both free: where the eggs are
                foreach (var o in _items)
                    if (!o.Done && o.Spawn.Rule == Rule.Egg && Mathf.Abs(o.Spawn.At - s.At) < 7f && o.Spawn.Lane != s.Lane) return o.Spawn.Lane > s.Lane ? 1 : -1;
            return right ? 1 : -1;
        }

        // ---- the box

        float _busyAt;

        /// <summary>60 pictures a second while somebody plays or stands there (the way from a jump to the screen is shorter), 30 with nobody, 10 after half a minute.</summary>
        void KeepPace()
        {
            if (!Application.isMobilePlatform || PerfSwitches.Get("fps") != "") return;
            BoxGraphics.FpsSetElsewhere = true;
            float now = Time.unscaledTime;
            bool there = _body != null && _body.HasPlayer || Keyboard.current != null && Keyboard.current.anyKey.isPressed || _state is State.Countdown || _state == State.Running && !_paused;
            if (there) _busyAt = now;
            int fps = now - _busyAt < 3f ? 60 : now - _busyAt < 30f ? 30 : 10;
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }

        /// <summary>PerfLab: autoplay=1 the run runs itself and nothing stops it, hour=(metres) holds a light.</summary>
        void Measured()
        {
            bool auto = PerfSwitches.Get("autoplay") == "1";
            if (auto && !_measured) { _measured = Invincible = Autopilot = true; TestStart(); }
            else if (!auto && _measured) _measured = Invincible = Autopilot = false;
            string hour = PerfSwitches.Get("hour");
            if (hour.Length > 0 && float.TryParse(hour, NumberStyles.Float, CultureInfo.InvariantCulture, out float m)) TestMetres = m;
        }
    }
}
