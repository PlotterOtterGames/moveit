using System;
using System.Collections.Generic;
using MoveIt.Games.Volley;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoveIt.Games.Arcade
{
    /// <summary>
    /// Lunapark!: one roller coaster through the whole fair (2026-12-25, instead of six booths). Two seats: the player's and Dino's, who gets up for a second player. On the way hang balloons to
    /// get with the hands, red and white bars to duck under, yellow boards with a shape to make (the rules: <see cref="RideRun"/>, what stands where: <see cref="RideCourse"/>). Nobody falls out and
    /// no ride ends early: one brings home more balloons or fewer, and the picture the ride's camera took. The next ride is a little quicker, at another hour of the day.
    /// <list type="bullet">
    /// <item>Both hands up start it (or OK); the remote's left and right choose one or two riders.</item>
    /// <item>Without a camera: ← → a hand to the next balloon, ↑ both hands (a shape, the big balloon), ↓ duck.</item>
    /// </list>
    /// PerfLab: autoplay=1 rides by itself (nothing saved), ride=1-12, mode=together, at=metres (starts there).
    /// </summary>
    public sealed class RideGame : MonoBehaviour
    {
        public enum Phase { Title, Riding, Home }

        [SerializeField] RideKit kit = new RideKit();

        /// <summary>It rides by itself (PerfLab autoplay=1, tests).</summary>
        public static bool Autoplay;
        public const string SaveKey = "arcade.ride";
        public const float JoinWait = 4f, RideFov = 63f, TitleFov = 48f, PhotoFov = 44f;

        public Phase Current { get; private set; }
        public RideRun Run => _run;
        public RideWorld World => _world;
        public RideSounds Sounds => _sounds;
        public PlayerSlots Slots => _slots;
        public Camera View => _camera;
        public RenderTexture Photo => _photo;
        public int Players { get => _players; set => _players = Mathf.Clamp(value, 1, 2); }
        public int Ride { get; private set; } = 1;
        public bool Paused => _paused;
        /// <summary>Everything that happened on the way (tests).</summary>
        public event Action<RideNews> Happened;
        /// <summary>Nothing is kept (tests).</summary>
        public bool Forget { get; set; }

        sealed class Seat
        {
            public readonly RideArms Arms = new RideArms();
            public RideRider Rider;
            public RiderDoes Does;
            public RidePilot Pilot;
            /// <summary>How often each kind of thing went well: the small person shows it until twice, again after two misses.</summary>
            public readonly int[] Well = new int[4], Badly = new int[4];
            public RideThing Hint;
            public float HintAge = -1f;
        }
        readonly Seat[] _seats = { new Seat(), new Seat() };

        BodyInput _input;
        MotionDebugOverlay _mirror;
        bool _mirrorWasVisible;
        Camera _camera, _photoCamera;
        RenderTexture _photo;
        RideWorld _world;
        RideShow _show;
        RideFx _fx;
        RideHud _hud;
        RideSounds _sounds;
        RideDino _dino;
        Transform _things, _car;
        RideRun _run;
        RideProgress _progress;
        readonly PlayerSlots _slots = new PlayerSlots { Area = Area };
        int _players = 1, _peopleAsked = 1, _stars, _starsTold, _shotAt;
        float _phaseTime, _busyAt, _readySince = -1f, _shake, _bump, _dark, _jolt, _wasSpeed;
        double _snapAt;
        bool _paused, _snapped, _best, _lab, _wooed, _wooedLoop, _braked, _splashed;
        Vector3 _carWas, _carGo;
        int _warm;

        /// <summary>The hips in the picture, room for both arms held out and up. The legs don't matter: one can ride from the couch.</summary>
        static readonly PlayArea Area = new PlayArea(BodyPart.Hips, side: 0.75f, above: 0.55f);

        // ---------------------------------------------------------------- it opens and closes

        void Start()
        {
            useGUILayout = false;
            _input = BodyInput.Instance != null ? BodyInput.Instance : FindAnyObjectByType<BodyInput>();
            PlayerGate.Use(_input, Area);
            _mirror = MotionSystem.Instance != null ? MotionSystem.Instance.GetComponent<MotionDebugOverlay>() : null;
            if (_mirror != null) { _mirrorWasVisible = _mirror.Visible; _mirror.Visible = false; }      // (the rider's arms are the player's own)
            _lab = PerfSwitches.Get("autoplay") == "1";
            if (_lab) Autoplay = true;
            _progress = new RideProgress(PlayerPrefs.GetString(SaveKey, ""));
            Ride = _progress.Ride;
            if (int.TryParse(PerfSwitches.Get("ride"), out int r)) Ride = Mathf.Clamp(r, 1, RideRules.Rides);
            if (PerfSwitches.Get("mode") == "together") _players = 2;

            float began = Time.realtimeSinceStartup;
            _camera = Camera.main;
            _camera.nearClipPlane = 0.12f;
            _camera.farClipPlane = 1500f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.cullingMask &= ~(1 << RideWorld.PhotoLayer);
            _world = new RideWorld(kit, transform);
            _things = new GameObject("Ride").transform;
            _things.SetParent(transform, false);
            _car = kit.Put("Car", kit.Toy(Color.white), _things).transform;
            _show = new RideShow(kit, _things);
            _fx = new RideFx(_things, kit.effects);
            _seats[0].Rider = new RideRider(kit, VolleyLooks.You, _things);
            _seats[1].Rider = new RideRider(kit, VolleyLooks.You2, _things);
            _dino = new RideDino(kit, _things);
            _photo = new RenderTexture(960, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Photo", antiAliasing = 1 };
            var go = new GameObject("Photo Camera");
            go.transform.SetParent(transform, false);
            _photoCamera = go.AddComponent<Camera>();
            _photoCamera.CopyFrom(_camera);
            _photoCamera.targetTexture = _photo;
            _photoCamera.cullingMask = ~(1 << RideWorld.WayLayer);
            _photoCamera.fieldOfView = PhotoFov;
            _photoCamera.depth = _camera.depth - 1f;
            _photoCamera.enabled = false;
            _hud = new RideHud(kit.ui, _photo);
            _sounds = new RideSounds(gameObject);
            _busyAt = Time.unscaledTime;
            Debug.Log($"[Ride] the fair is up in {(Time.realtimeSinceStartup - began) * 1000f:0} ms: {_world.Track.Length:0} m");
            if (_lab) Go();
            else ToTitle();
            _warm = 3;
        }

        void OnDestroy()
        {
            if (_lab) Autoplay = false;
            BoxGraphics.FpsSetElsewhere = false;
            if (_peopleAsked > 1) AndroidMotionService.SetPeople(1);
            foreach (var s in _seats) s.Rider?.Destroy();
            _dino?.Destroy();
            _fx?.Destroy();
            _world?.Destroy();
            _hud?.Dispose();
            kit.Destroy();
            if (_photo != null) { _photo.Release(); Destroy(_photo); }
            if (_mirror != null) _mirror.Visible = _mirrorWasVisible;
        }

        public static RideHour HourOf(int ride) => ((ride - 1) % 4) switch { 0 => RideHour.Day, 1 => RideHour.Golden, 2 => RideHour.Morning, _ => RideHour.Evening };

        void Set(Phase p)
        {
            Current = p;
            _phaseTime = 0f;
            _readySince = -1f;
            _slots.ClearReady();
            if (p != Phase.Riding) Debug.Log($"[Ride] {p}, ride {Ride}");
        }

        public void ToTitle()
        {
            _run = null;
            _show.Begin(null);
            _fx.Clear();
            _world.Hour(HourOf(Ride));
            _world.Station();
            _hud.Fade(0.35f);
            _dino.Visible = _players == 1;
            _dino.Play("Idle");
            Set(Phase.Title);
            GameAudio.PlayMusic("ride");
        }

        /// <summary>Off it goes: the ride one is on.</summary>
        public void Go()
        {
            var rules = new RideRules(Ride, _players, _lab ? 0 : _progress.Help);
            _run = new RideRun(new RideCourse(_world.Track, rules));
            _snapAt = _run.Course.ClockAt(_world.Track.Shot);
            _snapped = _wooed = _wooedLoop = _braked = _splashed = false;
            _show.Begin(_run);
            _fx.Clear();
            _world.Hour(HourOf(Ride));
            for (int k = 0; k < 2; k++)
            {
                var s = _seats[k];
                s.Pilot = new RidePilot(Ride * 7 + k, k == 0 ? RidePilot.Skill.Perfect : RidePilot.Skill.Good);
                s.HintAge = -1f;
                for (int i = 0; i < 4; i++) s.Well[i] = s.Badly[i] = 0;
            }
            if (_input != null && HasCamera) _input.PreferBody();
            if (_players == 1 && _input != null && _input.Gestures != null) _input.Gestures.Recenter();
            else _slots.Recenter();
            _hud.Fade(0.30f);
            _dino.Visible = _players == 1;
            _sounds.Play("bell");
            _shotAt = -1;
            _carGo = Vector3.zero;
            GameAudio.PlayMusic("ride");
            Set(Phase.Riding);
            Debug.Log($"[Ride] ride {Ride}, {_players} rider(s), help {(_lab ? 0 : _progress.Help)}: {_run.Course.Whole:0} s, {_run.Course.Of[0]} balloons");
            if (float.TryParse(PerfSwitches.Get("at"), out float at)) Skip(at);
        }

        /// <summary>The car is at that place of the way at once (tests, PerfLab): what is before it stays.</summary>
        public void Skip(float s)
        {
            double to = _run.Course.ClockAt(s);
            if (to > _run.Clock) _run.Step(to - _run.Clock);
            _run.News.Clear();
        }

        void Arrive()
        {
            var r = _run;
            float share = Mathf.Max(r.Share(0), _players == 2 ? r.Share(1) : 0f);
            _stars = RideRules.StarsFor(share);
            _starsTold = 0;
            _best = false;
            Debug.Log($"[Ride] home from ride {Ride}: {string.Join(" / ", r.Balloons[0], r.Balloons[1])} of {r.Course.Of[0]} balloons, {_stars} stars");
            if (!Autoplay && !Forget)
            {
                bool before = _progress.Best[Ride] > 0;
                _best = _progress.Record(Ride, share) && before;
                PlayerPrefs.SetString(SaveKey, _progress.ToString());
                PlayerPrefs.Save();
            }
            _show.Begin(null);
            _world.Station();
            _hud.Fade(0.30f);
            _dino.Play(_stars > 0 ? "Cheer" : "Wave");
            _sounds.Play("cheer", _stars > 0 ? 1f : 0.6f);
            GameAudio.Jingle("ride_won");
            foreach (var s in _seats) s.Rider.Glad(4f);
            Set(Phase.Home);
        }

        // ---------------------------------------------------------------- each frame

        bool HasCamera => PlayerGate.State(_input) != GateState.NoService;
        bool UsingKeys => !HasCamera || _players == 1 && _input != null && _input.UsingKeyboard;

        void Update()
        {
            KeepPace();
            if (GameNavigation.HandleCommonKeys(Current == Phase.Riding)) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            _phaseTime += dt;
            var tracker = MotionSystem.Instance != null ? MotionSystem.Instance.Tracker : null;
            _slots.Locked = Current == Phase.Riding && _players == 2;
            if (tracker != null) _slots.Update(tracker.Bodies);
            AskForPeople();
            ReadBodies(dt);
            switch (Current)
            {
                case Phase.Title:
                    if (RemoteInput.Left || RemoteInput.Right)
                    {
                        if (HasCamera || PerfSwitches.Get("mode") != "") _players = 3 - _players;
                        _dino.Visible = _players == 1;
                        _readySince = -1f;
                        _slots.ClearReady();
                        _sounds.Play("pick");
                        if (_input != null && HasCamera) _input.PreferBody();
                    }
                    if (ReadyToGo()) Go();
                    break;
                case Phase.Riding:
                    _paused = !Autoplay && !UsingKeys && Away();
                    if (!_paused) Roll(dt);
                    if (_run.Over) Arrive();
                    break;
                case Phase.Home:
                    if (_starsTold < _stars && _phaseTime > 0.8f + 0.32f * _starsTold) { _starsTold++; GameAudio.Sfx("ride_star", 0.9f, 1f + 0.12f * _starsTold, 0f); }
                    if (_phaseTime < 1.8f) break;
                    if (_lab && _phaseTime > 4f) { if (PerfSwitches.Get("ride") == "") Ride = Ride % RideRules.Rides + 1; Go(); break; }
                    if (RemoteInput.Left || RemoteInput.Right || RemoteInput.Up || RemoteInput.Down) { NextRide(); ToTitle(); break; }
                    if (ReadyToGo()) { NextRide(); Go(); }
                    break;
            }
            _hud.Step(dt);
        }

        void NextRide() { if (!Autoplay && !Forget) Ride = _progress.Ride; }

        /// <summary>What hands up (or OK) does on the screen showing (tests).</summary>
        public void Continue() { if (Current == Phase.Home) NextRide(); if (Current != Phase.Riding) Go(); }
        public void Choose(int ride) => Ride = Mathf.Clamp(ride, 1, RideRules.Rides);

        bool Away()
        {
            if (_players == 1) return PlayerGate.ShouldPause(_input);
            for (int k = 0; k < 2; k++) if (!_slots[k].SeenWithin(0.7f)) return true;
            return false;
        }

        void Roll(float dt)
        {
            if (Autoplay) for (int k = 0; k < _players; k++) { var p = _seats[k].Pilot.Step(_run, k, dt); _run.See(k, p); }
            else if (UsingKeys) Keys(dt);
            _run.Step(dt);
            foreach (var n in _run.News) Tell(n);
            _run.News.Clear();
            Along();
        }

        /// <summary>What the way itself does: the drop, the picture, the water, the brakes.</summary>
        void Along()
        {
            float s = _run.S;
            if (!_snapped && _run.Clock >= _snapAt - 0.02) { _snapped = true; Snap(); }
            if (!_wooed && s > RideCourse.DropFrom - 1f && s < RideCourse.DropTo) { _wooed = true; _sounds.Play("woo"); Cheerful(2.6f); }
            if (!_wooedLoop && s > RideCourse.LoopFrom && s < RideCourse.LoopTo) { _wooedLoop = true; _sounds.Play("woo", 0.8f, 1.08f); Cheerful(3f); }
            if (!_splashed && s > RideCourse.WaterFrom + 3f && s < RideCourse.WaterTo) { _splashed = true; _sounds.Play("splash"); }
            if (!_braked && _run.Course.Whole - _run.Clock < 1.9) { _braked = true; _sounds.Play("brake", 0.7f); }
        }
        void Cheerful(float seconds) { foreach (var q in _seats) q.Rider.Glad(seconds); _dino.Hop(); }

        /// <summary>The ride's own camera takes the picture: this frame's.</summary>
        void Snap()
        {
            _shotAt = Time.frameCount;
            _hud.Flash();
            _sounds.Play("shutter");
            Cheerful(2f);
        }

        void Tell(in RideNews n)
        {
            Happened?.Invoke(n);
            var seat = _seats[n.Seat];
            var t = n.Thing;
            var at = _show.Place(t, out var own);
            int kind = (int)t.Kind;
            bool well = n.Kind is RideNewsKind.Pop or RideNewsKind.Big or RideNewsKind.Under or RideNewsKind.Through;
            if (well) { seat.Well[kind]++; seat.Badly[kind] = 0; } else seat.Badly[kind]++;
            var frame = _world.Track.At(t.S);
            switch (n.Kind)
            {
                case RideNewsKind.Pop:
                    _show.Had(t);
                    _fx.Pop(at, _carGo, RideShow.Colours[t.Colour]);
                    _sounds.Pop(n.Row);
                    seat.Rider.Touch(t.Side, RideRider.Balloon(t.Place));
                    if (n.Row % 5 == 0) seat.Rider.Glad(1.2f);
                    _hud.Got(n.Seat);
                    break;
                case RideNewsKind.Big:
                    if (n.Seat == 0 || _players == 1)
                    {
                        _show.Had(t);
                        _fx.Pop(at, _carGo, RideShow.Colours[0], 2.1f);
                        _fx.Paper(at - frame.Up * 0.6f, _carGo, frame.Right, frame.Up, 26);
                        _sounds.Play("big");
                        _shake = 0.5f;
                    }
                    seat.Rider.Glad(1.6f);
                    _hud.Got(n.Seat);
                    break;
                case RideNewsKind.Under:
                    _sounds.Play("under", 0.8f);
                    _hud.Got(n.Seat);
                    break;
                case RideNewsKind.Bonk:
                    _show.Hit(t);
                    _sounds.Play("bonk");
                    seat.Rider.Oh(0.8f);
                    _shake = 0.8f;
                    break;
                case RideNewsKind.Through:
                    _fx.Paper(frame.Place(new Vector3(n.Seat == 0 ? -RideRider.Seat : RideRider.Seat, 1.1f, 0f)), _carGo, frame.Right * 0.5f, frame.Up, 26);
                    _sounds.Play("through");
                    seat.Rider.Shape(t.Shape[n.Seat]);
                    seat.Rider.Glad(1.3f);
                    _hud.Got(n.Seat);
                    break;
                case RideNewsKind.Crash:
                    _show.Broken(t, n.Seat);
                    _fx.Foam(frame.Place(new Vector3(n.Seat == 0 ? -RideRider.Seat : RideRider.Seat, 1.7f, 0f)), _carGo, frame.Right, frame.Up);
                    _sounds.Play("crash");
                    seat.Rider.Oh(0.7f);
                    _shake = 0.6f;
                    break;
            }
            if (n.Kind != RideNewsKind.Pop || n.Row % 10 == 0)
                Debug.Log($"[Ride] {n.Kind}{(t.Kind == RideKind.Board ? " " + RideShape.All[t.Shape[n.Seat]].Name : "")} at {t.S:0} m{(_players == 2 ? $" (seat {n.Seat + 1})" : "")}, row {n.Row}, {_run.Balloons[n.Seat]} balloons");
        }

        // ---------------------------------------------------------------- what the players do

        Body BodyOf(int k) => _players == 1 ? (k == 0 && MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null) : _slots[k].Body;

        void ReadBodies(float dt)
        {
            for (int k = 0; k < _players; k++)
            {
                var s = _seats[k];
                bool rides = Current == Phase.Riding && !_paused && !Autoplay && !UsingKeys;
                if (s.Arms.Read(BodyOf(k)) && rides)
                {
                    double now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
                    var p = s.Arms.Last;
                    p.T = _run.Clock - Math.Max(0.0, Math.Min(0.35, now - p.T));
                    _run.See(k, p);
                }
                s.Does = s.Arms.Step(dt);
            }
        }

        readonly float[] _key = new float[4];       // left, right, both, duck: how long they still hold
        /// <summary>The remote and the keyboard: a press takes the hand to the balloon that comes next.</summary>
        void Keys(float dt)
        {
            var kb = Keyboard.current;
            bool Held(Func<Keyboard, UnityEngine.InputSystem.Controls.KeyControl> k) => kb != null && k(kb).isPressed;
            if (RemoteInput.Left || Held(k => k.leftArrowKey)) _key[0] = 0.45f;
            if (RemoteInput.Right || Held(k => k.rightArrowKey)) _key[1] = 0.45f;
            if (RemoteInput.Up || RemoteInput.Confirm || Held(k => k.upArrowKey)) _key[2] = 0.45f;
            if (RemoteInput.Down || Held(k => k.downArrowKey)) _key[3] = 0.45f;
            for (int i = 0; i < 4; i++) _key[i] -= dt;
            var p = new RidePose { T = _run.Clock, SureL = true, SureR = true, HandL = new Vector2(-0.46f, -0.66f), HandR = new Vector2(0.46f, -0.66f), ElbowL = new Vector2(-0.47f, -0.36f), ElbowR = new Vector2(0.47f, -0.36f) };
            p.Down = _key[3] > 0f ? 0.42f : 0f;
            for (int side = -1; side <= 1; side += 2)
            {
                bool own = _key[side < 0 ? 0 : 1] > 0f, both = _key[2] > 0f;
                if (!own && !both) continue;
                Vector2 hand = RideRules.HandAt(side, 40f), elbow = hand * 0.55f;
                for (int i = _run.From; i < _run.Course.Things.Count; i++)
                {
                    var t = _run.Course.Things[i];
                    if (t.At - _run.Clock > 0.7) break;
                    if (_run.Done(i, 0) || t.At < _run.Clock - 0.1) continue;
                    if (t.Kind == RideKind.Balloon && t.Side == side) { hand = t.Place; break; }
                    if (t.Kind == RideKind.Big && both) { hand = _run.BigPlace(0, side); break; }
                    if (t.Kind == RideKind.Board && both) { RideRun.Places(RideShape.All[t.Shape[0]], side, out elbow, out hand); break; }
                }
                if (side < 0) { p.HandL = hand; p.ElbowL = elbow; } else { p.HandR = hand; p.ElbowR = elbow; }
            }
            _run.See(0, p);
        }

        bool ReadyToGo()
        {
            if (_players == 1)
            {
                _readySince = -1f;
                _slots.ClearReady();
                return _input != null && PlayerGate.StartPressed(_input) || RemoteInput.Confirm;
            }
            if (_slots[0].Ready && _slots[1].Ready || RemoteInput.Confirm && (_slots.BothCanPlay || !HasCamera)) return true;
            int ready = _slots[0].Ready ? 0 : _slots[1].Ready ? 1 : -1;
            if (ready < 0 || _slots.Present >= 2) { _readySince = -1f; return false; }
            if (_readySince < 0f) _readySince = Time.time;
            if (Time.time - _readySince < JoinWait) return false;
            // nobody else is there: Dino comes along
            MotionSystem.Instance?.Tracker.SetActive(_slots[ready].Body);
            _players = 1;
            return true;
        }

        void AskForPeople()
        {
            _peopleAsked = _players;
            if (_players == 1)
            {
                var body = MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null;
                AndroidMotionService.SetPeople(1, keep: body != null ? body.ServiceTrack : 0);
            }
            else AndroidMotionService.SetPeople(2, BoxGraphics.Current.TwoPlayerRuns);
        }

        int _late, _frames;
        bool _halfPace;
        /// <summary>On the box: 60 while it goes, 30 at the station, 10 with nobody there for half a minute.</summary>
        void KeepPace()
        {
            if (!Application.isMobilePlatform || PerfSwitches.Get("fps") != "") return;
            BoxGraphics.FpsSetElsewhere = true;
            float now = Time.unscaledTime;
            bool somebody = MotionSystem.Instance != null && MotionSystem.Instance.ActiveBody is { IsTracking: true };
            if (somebody || Keyboard.current != null && Keyboard.current.anyKey.isPressed || RemoteInput.Confirm || Autoplay) _busyAt = now;
            // a box that can't hold 60 goes on at an even 30 to the end of that ride (uneven frames are worse than fewer)
            if (Current != Phase.Riding) { _halfPace = false; _late = _frames = 0; }
            else if (Application.targetFrameRate == 60 && _phaseTime > 3f && !_paused)
            {
                _frames++;
                if (Time.unscaledDeltaTime > 0.022f) _late++;
                if (_frames >= 240) { _halfPace |= _late > 80; _late = _frames = 0; }
            }
            int fps = now - _busyAt > 30f ? 10 : Current == Phase.Riding && !_paused && now - _busyAt < 10f && !_halfPace ? 60 : 30;
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }

        // ---------------------------------------------------------------- shown (after Dino's animator)

        void LateUpdate()
        {
            if (_world == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f), step = _paused && Current == Phase.Riding ? 0f : dt;
            bool rides = Current == Phase.Riding && _run != null;
            float s = rides ? _run.S : _world.Track.Stand, speed = rides ? _run.Speed : 0f;
            var f = _world.Track.At(s);
            var turn = Quaternion.LookRotation(f.Ahead, f.Up);
            if (step > 0f) { var go = (f.At - _carWas) / step; _carGo = rides && go.sqrMagnitude < 900f ? go : f.Ahead * speed; }
            _carWas = f.At;

            // how the way throws them about: what the bend does and what the car's banking leaves of the weight (m/s²)
            var bend = _world.Track.Bend(s) * (speed * speed);
            var sway = rides ? new Vector2(-bend.x + Vector3.Dot(Vector3.down * 9.8f, f.Right), bend.y) : Vector2.zero;
            _jolt += dt * speed;
            var rattle = rides ? f.Up * (0.008f * Mathf.Sin(_jolt * 5.1f) * Mathf.InverseLerp(3f, 12f, speed)) : f.Up * (0.004f * Mathf.Sin(Time.time * 2f));
            _car.SetPositionAndRotation(f.At + rattle, turn);

            Seats(f, turn, sway, step, rides, rattle);

            float dark = rides && s > RideCourse.TentFrom - 2f && s < RideCourse.TentTo + 1f ? 1f : 0f;
            _dark = Mathf.MoveTowards(_dark, dark, dt * 3.5f);
            if (rides && s > RideCourse.WaterFrom + 2f && s < RideCourse.WaterTo - 2f && f.At.y < 1.2f && step > 0f) _fx.Splash(f.Place(new Vector3(0f, 0.1f, 0.5f)), _carGo, f.Right, Mathf.InverseLerp(4f, 14f, speed) * 1.4f + 0.4f);

            // the camera
            RideView v;
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 2.6f);
            if (rides)
            {
                _world.At(s);
                v = _world.Track.View(s);
                float a = _shake * _shake * 0.12f;
                var shaken = new Vector3(Mathf.Sin(Time.time * 61f), Mathf.Sin(Time.time * 53f + 1f), 0f) * a;
                var look = Quaternion.LookRotation(v.Look - v.Eye, v.Up);
                _camera.transform.SetPositionAndRotation(v.Eye + look * shaken, look);
                _camera.fieldOfView = RideFov;
            }
            else
            {
                v = _world.Track.Title(0.5f - 0.5f * Mathf.Cos(_phaseTime * 0.16f));
                _camera.transform.SetPositionAndRotation(v.Eye, Quaternion.LookRotation(v.Look - v.Eye, v.Up));
                _camera.fieldOfView = TitleFov;
            }

            if (rides) _show.Step(step, Makes(0), _players == 2 ? Makes(1) : true);
            foreach (var (at, colour) in _show.DinoHad) { _fx.Pop(at, _carGo, RideShow.Colours[colour]); _dino.Hop(); }
            _show.DinoHad.Clear();
            // everything the ride will need is drawn once in the first pictures, under the white they begin with (the box makes a shader ready the first time it is drawn: a stop of a tenth of a second)
            if (_warm > 0)
            {
                _warm--;
                var before = _camera.transform.position + _camera.transform.forward * 6f;
                if (_warm > 0) { _fx.Pop(before, Vector3.zero, RideShow.Colours[0]); _fx.Paper(before, Vector3.zero, f.Right, f.Up, 6); _shotAt = Time.frameCount; }
                else _fx.Clear();
            }
            _world.Step(dt, _camera.transform.position, _dark);
            _fx.Step(step, _camera, _carGo, speed);
            _sounds.Step(dt, speed, rides && s > RideCourse.LiftFrom && s < RideCourse.LiftTo + 6f ? 1f : 0f, rides ? 0.45f : 1f);

            // the picture: one frame seen from before the car
            bool snap = _shotAt == Time.frameCount;
            if (snap)
            {
                var p = _world.Track.Photo(s);
                _photoCamera.transform.SetPositionAndRotation(p.Eye, Quaternion.LookRotation(p.Look - p.Eye, p.Up));
            }
            if (_photoCamera.enabled != snap) { _photoCamera.enabled = snap; _world.Photo(snap); }
        }

        /// <summary>They make the next board's shape just now.</summary>
        bool Makes(int k)
        {
            var t = NextBoard(1.6f);
            return t != null && _run.Makes(k, t.Shape[k]);
        }
        RideThing NextBoard(float seconds)
        {
            for (int i = _run.From; i < _run.Course.Things.Count; i++)
            {
                var t = _run.Course.Things[i];
                if (t.At - _run.Clock > seconds) return null;
                if (t.Kind == RideKind.Board && t.At > _run.Clock) return t;
            }
            return null;
        }

        void Seats(in RideFrame f, Quaternion turn, Vector2 sway, float dt, bool rides, Vector3 rattle)
        {
            for (int k = 0; k < 2; k++)
            {
                var s = _seats[k];
                bool there = k < _players;
                s.Rider.Visible = there;
                if (!there) continue;
                var d = s.Does;
                if (rides && (Autoplay || UsingKeys) && _run.Knows(k))
                {
                    var p = _run.Pose(k);
                    d = new RiderDoes { HandL = p.HandL, HandR = p.HandR, ElbowL = p.ElbowL, ElbowR = p.ElbowR, Bent = true, Free = 1f, Down = p.Down };
                }
                else if (!rides && !HasCamera && !Autoplay) d = Waiting(k);
                if (Current == Phase.Home && (Autoplay || !HasCamera)) d = Happy(k);
                if (rides)
                {
                    // a hand that has the next balloon is drawn on it
                    for (int i = _run.From; i < _run.Course.Things.Count; i++)
                    {
                        var t = _run.Course.Things[i];
                        float left = (float)(t.At - _run.Clock);
                        if (left > 0.16f) break;
                        if (left < -0.02f || !_run.Takes(t, k) || _run.Done(i, k)) continue;
                        if (t.Kind == RideKind.Balloon && Vector2.Distance(t.Side < 0 ? d.HandL : d.HandR, t.Place) < _run.Rules.Reach) s.Rider.Touch(t.Side, RideRider.Balloon(t.Place));
                        else if (t.Kind == RideKind.Board && _run.Makes(k, t.Shape[k])) s.Rider.Shape(t.Shape[k]);
                        else if (t.Kind == RideKind.Bar && _run.Ducks(k)) d.Down = Mathf.Max(d.Down, 0.42f);
                    }
                }
                s.Rider.Pose(d, sway, dt, mirrored: !rides);
                s.Rider.Carry(f.Place(new Vector3(k == 0 ? -RideRider.Seat : RideRider.Seat, RideRider.Floor, RideRider.Back)) + rattle, turn);
            }
            if (!_dino.Visible) return;
            Vector2? left_ = null, right_ = null;
            float down = 0f;
            if (rides)
            {
                // a moment before it's time he does it: whoever doesn't know what to do looks at him
                for (int i = _run.From; i < _run.Course.Things.Count; i++)
                {
                    var t = _run.Course.Things[i];
                    float left = (float)(t.At - _run.Clock);
                    if (left > 1.15f) break;
                    if (left < -0.10f) continue;
                    if (t.Kind == RideKind.Balloon) { if (t.Side < 0) left_ ??= RideShow.DinosWay(t.Place); else right_ ??= RideShow.DinosWay(t.Place); }
                    else if (t.Kind == RideKind.Bar) { if (left < 0.75f) down = 1f; }
                    else { left_ ??= new Vector2(-0.55f, 0.8f); right_ ??= new Vector2(0.55f, 0.8f); }
                }
                bool falls = _run.S > RideCourse.DropFrom && _run.S < RideCourse.DropTo;
                if (falls) { left_ ??= new Vector2(-0.45f, 0.9f); right_ ??= new Vector2(0.45f, 0.9f); }
                _dino.Play("Idle");
            }
            else if (Current == Phase.Title) _dino.Play(_phaseTime % 13f > 8.5f && _phaseTime % 13f < 11.4f ? "Wave" : "Idle", 0.35f);
            _dino.Pose(f.Place(new Vector3(RideRider.Seat, RideDino.Up, RideRider.Back + 0.02f)) + rattle, turn, left_, right_, down, sway, dt);
        }

        static RiderDoes Waiting(int k)
        {
            // (without a camera: a wave now and then)
            float t = Time.time + k * 2.3f, w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(t * 0.7f) * 3f - 1.6f));
            var rest = new Vector2(0.46f, -0.66f);
            var up = RideRules.HandAt(1, 58f + 14f * Mathf.Sin(t * 8f));
            return new RiderDoes { Free = 1f, HandL = new Vector2(-0.46f, -0.66f), HandR = Vector2.Lerp(rest, up, w) };
        }
        static RiderDoes Happy(int k)
        {
            float a = 55f + 9f * Mathf.Sin(Time.time * 7f + k);
            return new RiderDoes { Free = 1f, HandL = RideRules.HandAt(-1, a), HandR = RideRules.HandAt(1, a) };
        }

        // ---------------------------------------------------------------- the screen

        static RidePicture Picture(RideThing t) => t.Kind switch { RideKind.Bar => RideSheet.Duck, RideKind.Board => RideSheet.Shape, RideKind.Big => RideSheet.Big, _ => t.Side < 0 ? RideSheet.PopLeft : RideSheet.Pop };

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || _hud == null) return;
            float w = GameHud.Begin();
            _hud.Begin(w);
            switch (Current)
            {
                case Phase.Title:
                    _hud.Title(Ride, _progress.Best[Ride], _players, HasCamera, _phaseTime);
                    Starts(w);
                    break;
                case Phase.Riding:
                    for (int k = 0; k < _players; k++)
                    {
                        _hud.Count(k, _players, _run.Balloons[k]);
                        var s = _seats[k];
                        var t = RideShow.Coming(_run, k, 2.3f);
                        bool shows = t != null && !Autoplay && (s.Well[(int)t.Kind] < (t.Kind == RideKind.Balloon ? 3 : 2) || s.Badly[(int)t.Kind] >= 3);
                        if (!shows) { s.Hint = null; continue; }
                        if (s.Hint == null || s.Hint.Group != t.Group) { s.Hint = t; s.HintAge = Time.time; }
                        _hud.Hint(Picture(s.Hint), k == 0 ? 190f : w - 190f, Time.time - s.HintAge);
                    }
                    if (_paused)
                    {
                        if (_players == 1) _hud.StepIn(w * 0.5f, w);
                        else for (int k = 0; k < 2; k++) if (!_slots[k].SeenWithin(0.7f)) _hud.StepIn(k == 0 ? w * 0.25f : w * 0.75f, w * 0.5f);
                        string hint = _players == 1 ? PlayerGate.PlacementHint(_input) : null;
                        if (!string.IsNullOrEmpty(hint) && _input.HasPlayer) _hud.Say(hint, w * 0.5f, 900f);
                    }
                    break;
                case Phase.Home:
                    _hud.Home(_players, _run.Balloons, _stars, _best, _phaseTime);
                    if (_phaseTime > 1.8f) Starts(w);
                    break;
            }
            _hud.Draw(GUI.matrix);
        }

        /// <summary>Both hands up starts it: a small person a player.</summary>
        void Starts(float w)
        {
            if (_players == 1)
            {
                var state = PlayerGate.State(_input);
                _hud.Start(w - 250f, state != GateState.NoPlayer, false, Color.white, 0, true);
                string hint = state == GateState.Placing ? PlayerGate.PlacementHint(_input) : null;
                if (!string.IsNullOrEmpty(hint)) _hud.Say(hint, w * 0.5f, 1000f);
                return;
            }
            int left = _readySince >= 0f ? Mathf.CeilToInt(JoinWait - (Time.time - _readySince)) : 0;
            for (int k = 0; k < 2; k++)
            {
                var s = _slots[k];
                _hud.Start(w - 400f + 220f * k, s.Present, s.Ready, RideHud.Seats[k], !s.Ready && _slots[1 - k].Ready ? left : 0, false);
            }
            if (_slots.TooClose) _hud.Say(CommonStrings.T("Largohuni pak nga njëri-tjetri", "Move a little apart"), w * 0.5f, 1000f);
        }
    }
}
