using System;
using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace MoveIt.Games.Space
{
    /// <summary>
    /// Yjet! (2026-12-24, night; the user: "i want it like the original where you explore the space to find planets until you find them all. i want the feel like mario galaxy"). An astronaut among small round
    /// worlds with a gravity of their own: he runs round them, leaps, opens his jetpack's wings and flies out between them, and whatever he comes near draws him down onto its ground, feet first. A world sleeps
    /// till he lands on it; then its colours come as far as he has seen it. Nothing leads him (2026-12-25, the user: "it feels kind of linear and not exploring"): the planets he doesn't know are dark, a glint far off,
    /// the other stars stand in the sky, and he can fly to any of them: 52 systems, some 330 planets, all from one seed
    /// (<see cref="Galaxy"/>). The rules have no engine in them (<see cref="Voyage"/>, <see cref="Astronaut"/>, <see cref="BodyReader"/>).
    /// PerfLab: autoplay=1 (explores by itself, nothing saved), system=0-51, hud=0.
    /// </summary>
    public sealed class VoyageGame : MonoBehaviour
    {
        public enum State { Making, Title, Playing, Map }

        [SerializeField] SpaceArt art;
        [SerializeField] Material glass, world;
        [SerializeField] Light sun;

        // ---- for the tests
        public static bool Autoplay, KeepNothing;
        public static int StartSystem = -1;
        public State Current => _state;
        public Voyage Voyage => _v;
        public GalaxyProgress Progress => _progress;
        public Galaxy Galaxy => _galaxy;
        public Moves Moves => _moves;
        public VoyageCamera Eye => _eye;
        public Pilot Self => _self;
        /// <summary>What he does instead of the player.</summary>
        public Func<Moves> Instead;
        /// <summary>The eye's place for a picture, whatever happens.</summary>
        public VoyageCamera.Shot? Pictured;

        const string Kept = "galaxy.progress";
        readonly ExploreInput _in = new ExploreInput();
        readonly List<SmallWorld> _worlds = new List<SmallWorld>();
        readonly List<Transform> _stars = new List<Transform>();
        readonly Pilot _self = new Pilot(Pilot.Kind.Curious, 0.3f, 0.15f, 3) { Stays = 6f };
        readonly List<SmallWorld> _coming = new List<SmallWorld>();
        Galaxy _galaxy;
        GalaxyProgress _progress;
        GalaxyMap _map;
        Voyage _v;
        StarSystem _system;
        BodyInput _body;
        Camera _camera;
        VoyageCamera _eye;
        SpaceSky _sky;
        SpaceFx _fx;
        SpaceHud _hud;
        SpaceSounds _sounds;
        AstronautView _view;
        Mesh _ball;
        Material _sunSkin, _starSkin;
        Transform _sunBall;
        MotionDebugOverlay _mirror;
        Moves _moves;
        State _state = State.Making;
        bool _mirrorWas = true, _lab, _flying, _ran, _flew;
        float _hue = -1f, _tell, _since, _rushed, _allAt = -1f;
        int _comingTo = -1;
        bool _end;
        float _time, _cover = 1f, _coverTo = 1f, _steps, _dust, _busyAt, _spin, _speck, _trail, _bitsAt = -10f, _run, _wait;
        int _bits;
        Quaternion _facing = Quaternion.identity;
        Vector3 _lightUp = Vector3.up, _feet;
        bool _faced;

        void Start()
        {
            useGUILayout = false;
            _lab = PerfSwitches.Get("autoplay") == "1";
            Autoplay |= _lab;
            _camera = Camera.main;
            _body = BodyInput.Instance;
            PlayerGate.Use(_body, new PlayArea(BodyPart.Knees, side: 0.9f));
            _mirror = MotionSystem.Instance != null ? MotionSystem.Instance.GetComponent<MotionDebugOverlay>() : null;
            if (_mirror != null) { _mirrorWas = _mirror.Visible; _mirror.Visible = false; }
            _galaxy = new Galaxy();
            _progress = new GalaxyProgress(_galaxy, Saves ? PlayerPrefs.GetString(Kept, "") : "");
            _map = new GalaxyMap(_galaxy);
            _sky = new SpaceSky(art, transform);
            _fx = new SpaceFx(art.glow);
            _hud = new SpaceHud(art.sheet);
            _sounds = new SpaceSounds(transform);
            _view = new AstronautView(glass, art.toy, transform);
            _eye = new VoyageCamera(_camera);
            _ball = Sphere();
            _sunSkin = new Material(art.toy);
            _sunSkin.SetFloat("_Glow", 1f);
            _sunBall = Make("Star", _ball, _sunSkin);
            _starSkin = new Material(art.toy);
            _starSkin.SetFloat("_Glow", 0.28f);
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            int first = StartSystem >= 0 ? StartSystem : int.TryParse(PerfSwitches.Get("system"), out int s) ? Mathf.Clamp(s, 0, Galaxy.Systems - 1) : _progress.System;
            Enter(first);
            _busyAt = Time.unscaledTime;
            GameAudio.PlayMusic("voyage");
        }

        bool Saves => !Autoplay && !KeepNothing && Instead == null;

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            if (_lab) Autoplay = false;
            if (_mirror != null) _mirror.Visible = _mirrorWas;
            BoxGraphics.FpsSetElsewhere = false;
            Clear();
            SpaceSky.NoNight();
            _view?.Dispose();
            _sky?.Dispose();
            _fx?.Dispose();
            _hud?.Dispose();
            Destroy(_ball);
            Destroy(_sunSkin);
            Destroy(_starSkin);
        }

        // ---- a system

        void Clear()
        {
            foreach (var w in _worlds) w.Dispose();
            _worlds.Clear();
            foreach (var w in _coming) w.Dispose();
            _coming.Clear();
            _comingTo = -1;
            foreach (var s in _stars) if (s != null) Destroy(s.gameObject);
            _stars.Clear();
            _v = null;
        }

        static Color Of(StarKind k) => k switch
        {
            StarKind.Red => new Color(1f, 0.52f, 0.36f), StarKind.Orange => new Color(1f, 0.70f, 0.38f), StarKind.Yellow => new Color(1f, 0.86f, 0.48f), StarKind.White => new Color(0.97f, 0.96f, 1f), _ => new Color(0.62f, 0.80f, 1f),
        };

        /// <summary>The planets of a system begin to be made.</summary>
        void Enter(int system)
        {
            Clear();
            Under(_galaxy.All[system]);
            foreach (var p in _system.Planets) _worlds.Add(new SmallWorld(p, art, world, transform));
        }

        void Under(StarSystem s)
        {
            _system = s;
            _sunSkin.SetColor("_Coat", Of(s.Star));
            _sunBall.localScale = Vector3.one * s.StarRadius;
        }

        static bool AllMade(List<SmallWorld> worlds)
        {
            bool all = true;
            foreach (var w in worlds) { if (w.Work()) return false; all &= w.Ready; }
            return all;
        }

        /// <summary>He is off to another star: its planets are made while he flies.</summary>
        void Come(int system)
        {
            foreach (var w in _coming) w.Dispose();
            _coming.Clear();
            _comingTo = system;
            foreach (var p in _galaxy.All[system].Planets) { var w = new SmallWorld(p, art, world, transform); w.Show(false); _coming.Add(w); }
        }

        /// <summary>From one star to the next without a cut: the old one is out of sight behind him, the new one's light before him.</summary>
        void Swap()
        {
            var was = _v;
            foreach (var w in _worlds) w.Dispose();
            foreach (var s in _stars) if (s != null) Destroy(s.gameObject);
            _stars.Clear();
            _worlds.Clear();
            _worlds.AddRange(_coming);
            _coming.Clear();
            Under(_galaxy.All[_comingTo]);
            _comingTo = -1;
            Settle();
            _v.Arrive(was.Heading, was.Up);
            var by = _v.At - was.At;
            _eye.Shift(by);
            _fx.Shift(by);
            _since = 0f;
        }

        /// <summary>The rules of the system he is in now, and its launch stars.</summary>
        void Settle()
        {
            _v = new Voyage(_system, p => _worlds[p.Index].Ground, _progress.Has, _galaxy, i => _progress.Whole(_galaxy.All[i]));
            foreach (var s in _v.Stops)
            {
                foreach (var o in _worlds[s.Planet.Index].Grown)
                {
                    float wide = Growth.Solid(o.What) * o.Size;
                    if (wide > 0f) s.Him.Solids.Add((o.Up, wide, o.Altitude + Growth.Tall(o.What) * o.Size));
                }
                var t = Make("Launch star", art.Of("Star"), _starSkin);
                t.gameObject.SetActive(false);
                _stars.Add(t);
            }
        }

        void Begin()
        {
            Settle();
            int on = -1;
            for (int i = 0; i < _v.Stops.Count && on < 0; i++) if (_v.Stops[i].Found) on = i;
            _faced = false;
            if (on < 0) { _v.Arrive(Vector3.forward, Vector3.up); _eye.To(VoyageCamera.Shot.Warp, true); return; }
            var up = Meadow(_v.Stops[on]);
            _v.Stand(on, up, Globe.Side(up));
            _eye.To(VoyageCamera.Shot.Title, true);
        }

        /// <summary>An even dry place in the open.</summary>
        static Vector3 Meadow(Stop s)
        {
            var rng = new System.Random(s.Planet.Id + 5);
            var best = Vector3.up;
            float least = float.MaxValue;
            for (int i = 0; i < 260; i++)
            {
                float y = (float)rng.NextDouble() * 1.4f - 0.4f, a = (float)rng.NextDouble() * 6.2832f, r = Mathf.Sqrt(1f - y * y);
                var up = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
                float cost = s.Ground.Rough(up, 4f) + (s.Ground.Water(up) ? 9f : 0f);
                foreach (var o in s.Him.Solids) cost += Mathf.Max(0f, 4.5f + o.wide - Globe.Between(o.up, up) * s.Radius);
                if (cost < least) { least = cost; best = up; }
            }
            return best;
        }

        Transform Make(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        /// <summary>A white ball for Tundu/YjetToy to colour.</summary>
        static Mesh Sphere()
        {
            const int n = 32, m = 20;
            var v = new Vector3[(n + 1) * (m + 1)];
            var white = new Color[v.Length];
            var open = new Vector2[v.Length];
            var coat = new Vector2[v.Length];
            var t = new int[n * m * 6];
            for (int i = 0; i <= m; i++)
                for (int j = 0; j <= n; j++)
                {
                    float a = Mathf.PI * i / m, b = 2f * Mathf.PI * j / n;
                    int q = i * (n + 1) + j;
                    v[q] = new Vector3(Mathf.Cos(b) * Mathf.Sin(a), Mathf.Cos(a), Mathf.Sin(b) * Mathf.Sin(a));
                    white[q] = Color.white; open[q] = new Vector2(1f, 0f); coat[q] = new Vector2(0f, 0.5f);
                }
            for (int i = 0, k = 0; i < m; i++)
                for (int j = 0; j < n; j++) { int a = i * (n + 1) + j, b = a + n + 1; t[k++] = a; t[k++] = a + 1; t[k++] = b; t[k++] = a + 1; t[k++] = b + 1; t[k++] = b; }
            return new Mesh { name = "Star", vertices = v, normals = v, colors = white, uv = open, uv2 = coat, triangles = t };
        }

        // ---- every picture

        void Update()
        {
            KeepPace();
            if (GameNavigation.HandleCommonKeys()) return;
            if (RemoteInput.BackNotBackspace) { GameNavigation.BackToMenu(); return; }
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _time += dt;
            var motion = MotionSystem.Instance;
            var b = motion != null && motion.IsConnected ? motion.ActiveBody : null;
            if (b != null && !b.IsTracking) b = null;
            _in.Read(b, dt);
            _cover = Mathf.MoveTowards(_cover, _coverTo, dt / 0.55f);
            _fx.Step(dt);
            bool made = _v != null || AllMade(_worlds);
            _hue = _system == null ? _hue : _hue < 0f ? _system.Hue : Mathf.Repeat(_hue + (Mathf.Repeat(_system.Hue - _hue + 0.5f, 1f) - 0.5f) * (1f - Mathf.Exp(-dt / 0.8f)), 1f);
            SpaceSky.Night(_hue);

            if (_state == State.Map)
            {
                _map.Step(dt, _camera);
                Light(dt, Vector3.up, Vector3.zero);
                _sounds.Step(dt, null, 0f);
                bool enough = _end ? _time > GalaxyMap.Seconds + 5f : _map.Over || _time > 0.8f && RemoteInput.Confirm;
                if (enough) _coverTo = 1f;
                if (_coverTo < 1f || _cover < 1f) return;
                if (_end) { _end = false; Enter(_galaxy.Home); _state = State.Making; return; }
                _state = State.Playing;
                _coverTo = 0f;
                return;
            }
            if (_state == State.Making)
            {
                _sounds.Step(dt, null, 0f);
                if (!made) return;
                Begin();
                _state = _v.Place == Place.Warp ? State.Playing : State.Title;
                _coverTo = 0f;
                _time = 0f;
            }
            if (_state == State.Title)
            {
                // he stands there, looks about, hops: somebody waiting to be off
                _moves = new Moves { Jump = Mathf.Repeat(_time, 5.5f) > 4.6f && Mathf.Repeat(_time - dt, 5.5f) <= 4.6f };
                if (_time > 0.8f && (PlayerGate.StartPressed(_body) || Autoplay || Instead != null)) Off(b);
            }
            else if (Instead == null && !Autoplay && _time > 1f && _coverTo < 1f && RemoteInput.Confirm && !(Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) && _v.Place == Place.Planet) Map(false);
            else _moves = Instead != null ? Instead() : Autoplay && _in.Quiet > 1f ? _self.Step(dt, _v) : _in.Moves;

            _v.Step(dt, _moves);
            foreach (var e in _v.Events) Now(e.what, e.stop);
            if (_v.Place == Place.Planet) foreach (var d in _v.Him.Deeds) Did(d.what, d.much);
            Him(dt);
            Stirs(dt);
            for (int i = 0; i < _worlds.Count; i++) { var s = _v.Stops[i]; _worlds[i].Wake(s.WokeAt, s.Seen, dt); }
            Stars(dt);
            Look(dt);
            _tell -= dt;
            _since += dt;
            Call();
            if (_comingTo >= 0 && AllMade(_coming) && _v.Gone) Swap();
            // the very last one found: all of it from outside
            if (_allAt > 0f && Time.time - _allAt > 6f) { _allAt = -1f; Map(true); }
        }

        /// <summary>The galaxy from outside, for a moment.</summary>
        public void ShowMap() => Map(false);

        void Map(bool end)
        {
            _end = end;
            _map.Begin(_system.Id, -1);
            _state = State.Map;
            _time = 0f;
            _cover = 1f;
            _coverTo = 0f;
        }

        /// <summary>Nothing new for a while: the nearest planet he doesn't know lets itself be heard, and its glint flares.</summary>
        void Call()
        {
            const float quiet = 20f, every = 6f;
            if (_state != State.Playing || _v.Left == 0 || _v.Place is Place.Warp or Place.Launch || _since < quiet) return;
            if (Mathf.Repeat(_since - quiet, every) < Mathf.Repeat(_since - quiet - Time.deltaTime, every)) GameAudio.Sfx("yjet_ding", 0.35f, 0.75f);
        }

        /// <summary>Off, from the title.</summary>
        void Off(Body b)
        {
            _state = State.Playing;
            _time = 0f;
            _in.Start(b);
            GameAudio.Sfx("yjet_off", 0.8f);
        }

        // ---- what happens

        static readonly Color Gold = new Color(1f, 0.82f, 0.36f);

        void Now(Happens e, int i)
        {
            switch (e)
            {
                case Happens.Found:
                {
                    var p = _v.Stops[i].Planet;
                    _progress.Find(p.Id);
                    _progress.System = _system.Id;
                    if (Saves) { PlayerPrefs.SetString(Kept, _progress.Save()); PlayerPrefs.Save(); }
                    _hud.Popped(i);
                    _tell = 4.5f;
                    _since = 0f;
                    if (_progress.All) _allAt = Time.time;
                    int n = 0;
                    foreach (var s in _v.Stops) if (s.Found) n++;
                    SpaceSounds.Star(n);
                    _view.Cheer(1.5f);
                    _fx.Burst(_v.At + _v.Up * 1.2f, Vector3.zero, Gold, 18, 8f, 0.8f);
                    break;
                }
                case Happens.AllHere: GameAudio.Jingle("yjet_whole"); break;
                case Happens.Shows: if (_state == State.Playing) SpaceSounds.Ding(3); break;
                // all of it seen
                case Happens.Whole: SpaceSounds.Ding(5); _view.Cheer(1.0f); _fx.Burst(_v.At + _v.Up * 1.6f, _v.Up * 3f, Color.white, 10, 6f, 0.6f); break;
                case Happens.Here: _tell = 4.5f; _since = 0f; break;
                case Happens.Away:
                    Come(i);
                    if (_v.Place == Place.Warp) { GameAudio.Sfx("yjet_off", 0.8f, 0.8f); GameAudio.Sfx("yjet_whoosh", 0.9f, 0.6f); _eye.Shake(0.3f); _view.Face(Chibi.Face.Grin, 3f); }
                    break;
                case Happens.Launched:
                    GameAudio.Sfx("yjet_whoosh", 1f, 0.85f);
                    GameAudio.Sfx("yjet_loose", 0.8f);
                    _eye.Shake(0.5f);
                    _spin = 0f;
                    _view.Face(Chibi.Face.Grin, 3f);
                    _fx.Burst(_v.At + _v.Up * 0.8f, _v.Way * 0.1f, Gold, 26, 11f, 1f);
                    break;
                case Happens.Caught: GameAudio.Sfx("yjet_whoosh", 0.35f, 1.3f); break;
                case Happens.Left: GameAudio.Sfx("yjet_whoosh", 0.45f, 0.8f); break;
                case Happens.Bit:
                    _bits = Time.time - _bitsAt < 1.1f ? _bits + 1 : 0;
                    _bitsAt = Time.time;
                    SpaceSounds.Dust(_bits);
                    _fx.Burst(_v.Bits[i].at, _v.Way * 0.3f, Gold, 4, 3f, 0.42f);
                    break;
            }
        }

        void Did(Deed d, float much)
        {
            var at = _v.At;
            var up = _v.Up;
            switch (d)
            {
                case Deed.Jumped: GameAudio.Sfx("yjet_hop", 0.55f); Dust(at, 6, 2.2f, 0.5f); break;
                case Deed.TookOff: GameAudio.Sfx("yjet_whoosh", 0.8f); Dust(at, 14, 5f, 0.8f); _eye.Shake(0.25f); _flew = true; break;
                case Deed.Landed: GameAudio.Sfx("yjet_bump", 0.35f + 0.3f * much, 1.15f); Dust(at, 6 + (int)(9 * much), 3f + 2f * much, 0.7f); _view.Land(much); break;
                case Deed.Splashed:
                    GameAudio.Sfx("yjet_splash", 0.4f + 0.4f * much);
                    for (int i = 0; i < 16; i++) { var s = Vector3.ProjectOnPlane(_fx.Ball(), up); _fx.Throw(SpaceFx.Shape.Puff, at + s * 0.5f, s * 3f + up * (3f + 3f * _fx.R()) * (0.5f + much), new Color(1f, 1f, 1f, 0.85f), 0.7f, 0.35f, 0.7f, false, 0.6f, up * -9f); }
                    break;
                case Deed.Boosted: GameAudio.Sfx("yjet_whoosh", 0.7f, 1.2f); _eye.Shake(0.2f); break;
            }
        }

        Color Earth(Vector3 up)
        {
            var (rgb, _) = _v.Stop.Planet.World.Look.At(_v.Stop.Ground.Map(up));
            return Color.Lerp(new Color(rgb.R, rgb.G, rgb.B), Color.white, 0.45f);
        }

        void Dust(Vector3 at, int many, float speed, float size)
        {
            if (_v.Stop.Ground.Water(_v.Up)) return;
            var c = Earth(_v.Up);
            c.a = 0.75f;
            for (int i = 0; i < many; i++)
            {
                var s = Vector3.ProjectOnPlane(_fx.Ball(), _v.Up).normalized;
                _fx.Throw(SpaceFx.Shape.Puff, at + s * 0.3f + _v.Up * 0.15f, s * speed * (0.6f + 0.6f * _fx.R()) + _v.Up * 0.8f, c, 0.55f + 0.25f * _fx.R(), size * 0.5f, size * 1.4f, false, 3f);
            }
        }

        // ---- he

        void Him(float dt)
        {
            var going = _v.Place == Place.Planet ? _v.Him.Going : _v.Place is Place.Launch or Place.Warp || _v.Wings ? Going.Jet : Going.Air;
            var up = _v.Up;
            var ahead = _v.Ahead;
            if (_v.Place == Place.Space && going == Going.Air) ahead -= up * Vector3.Dot(ahead, up);
            var facing = Quaternion.LookRotation(ahead.sqrMagnitude > 1e-5f ? ahead : Globe.Side(up), up);
            float off = Quaternion.Angle(_facing, facing);
            // (another planet's down is another way: he comes round to it, he doesn't snap)
            _facing = _faced ? Quaternion.RotateTowards(_facing, facing, Mathf.Min(off * (1f - Mathf.Exp(-dt / 0.05f)), 460f * dt)) : facing;
            _faced = true;
            _feet = _v.At;
            if (_v.Place == Place.Launch) _spin += dt;
            float round = Mathf.Clamp01(_spin / 0.9f);
            var act = _v.Place == Place.Planet ? AstronautView.Act.Of(_v.Him) : new AstronautView.Act
            {
                Going = going, Speed = _v.Speed, Bank = _v.Lean, Pace = 0f, Rise = -8f,
                Flung = _v.Place == Place.Launch ? _v.To < 0 ? 1f : 1f - Mathf.InverseLerp(0.82f, 1f, _v.Along) : _v.Place == Place.Warp ? _v.Toward < 0 ? 1f - Mathf.InverseLerp(0.7f, 1f, _v.Along) : Mathf.InverseLerp(0f, 0.35f, _v.Along) : 0f, Spin = _v.Place == Place.Launch ? 720f * (1f - (1f - round) * (1f - round)) : 0f,
            };
            Vector3? sees = _state == State.Title ? _camera.transform.position : (Vector3?)null;
            if (_state == State.Playing && going == Going.Foot && _v.Stop.HasStar && _v.Stop.StarFor > 0f && (_v.Stop.StarAt - _v.At).sqrMagnitude < 24f * 24f) sees = _v.Stop.StarAt;
            else if (_state == State.Playing) { int next = _v.Nearest(_v.At, true); if (next >= 0 && next != _v.Here) sees = _v.Stops[next].At; }
            _view.Pose(dt, act, _feet, _facing, _in.ByCamera ? _in.Left : null, _in.ByCamera ? _in.Right : null, _moves.Climb, sees);
            _flying = going == Going.Jet;
            _sounds.Step(dt, _flying && _v.Place == Place.Planet ? _v.Him.Jet : null, _cover > 0.5f ? 0.2f : 0.9f);
            if (_v.Place == Place.Planet && going == Going.Foot && _state == State.Playing) { _run += _v.Him.Pace * dt; if (_run > 9f) _ran = true; }
            _wait = _state == State.Playing && _v.Place == Place.Planet && going == Going.Foot && _v.Him.Stood > 0.2f ? _wait + dt : 0f;
        }

        /// <summary>His steps and what they stir up; the dust of the night going by, that one feels how fast one is; the tail of a launch.</summary>
        void Stirs(float dt)
        {
            var up = _v.Up;
            if (_v.Place == Place.Planet)
            {
                var h = _v.Him;
                if (h.Going == Going.Foot && h.Pace > 1f && (_steps += h.Pace * 1.45f * dt / Mathf.PI) >= 1f)
                {
                    _steps -= 1f;
                    if (h.Swims) { GameAudio.Sfx("yjet_splash", 0.12f, 1.5f); _fx.Throw(SpaceFx.Shape.Ring, _feet + up * 0.5f, Vector3.zero, new Color(1f, 1f, 1f, 0.5f), 0.9f, 0.8f, 2.6f, false); }
                    else { GameAudio.Sfx("yjet_step", 0.30f, 0.92f + 0.16f * _fx.R()); Dust(_feet - h.Ahead * 0.3f, 2, 1.2f, 0.38f); }
                }
                if (h.Going != Going.Jet || h.Clearance > 5f) return;
                bool water = _v.Stop.Ground.Water(up);
                for (_dust += dt * 30f * (1f - h.Clearance / 5f); _dust > 1f; _dust -= 1f)
                {
                    var s = Vector3.ProjectOnPlane(_fx.Ball(), up).normalized;
                    var c = water ? Color.white : Earth(up);
                    c.a = water ? 0.8f : 0.55f;
                    _fx.Throw(SpaceFx.Shape.Puff, _v.Stop.At + up * (_v.Stop.Radius + h.Under + 0.2f) + s * 0.5f, s * (3f + 3f * _fx.R()) + up * (water ? 2.5f : 0.7f), c, 0.6f, 0.3f, water ? 0.8f : 1.5f, false, 1.6f, water ? up * -7f : default);
                }
                return;
            }
            float speed = _v.Speed;
            var way = speed > 1f ? _v.Way / speed : _v.Ahead;
            _rushed += speed * dt;
            if (_v.Place == Place.Warp) return;
            for (_speck += dt * Mathf.Min(speed, 90f) * 0.55f; _speck > 1f; _speck -= 1f)
            {
                var s = Vector3.ProjectOnPlane(_fx.Ball(), way);
                _fx.Throw(SpaceFx.Shape.Soft, _feet + way * (26f + 26f * _fx.R()) + s.normalized * (3.5f + 13f * _fx.R()), Vector3.zero, new Color(0.80f, 0.88f, 1f, 0.9f), 1.5f, 0.55f, 0.48f, true, 0f);
            }
            if (_v.Place != Place.Launch) return;
            for (_trail += dt * 40f; _trail > 1f; _trail -= 1f)
            {
                bool star = _fx.R() < 0.4f;
                _fx.Throw(star ? SpaceFx.Shape.Star : SpaceFx.Shape.Soft, _feet + up * 0.6f - way * (speed * dt * _fx.R()) + _fx.Ball() * 0.45f, way * speed * 0.06f + _fx.Ball(), Color.Lerp(Gold, Color.white, 0.5f * _fx.R()), 0.9f, star ? 0.7f : 1.6f, 0.1f, !star, 1f, default, 3f);
            }
        }

        /// <summary>The launch stars: friendly, turned to whoever looks, spinning up as he comes near.</summary>
        void Stars(float dt)
        {
            for (int i = 0; i < _stars.Count; i++)
            {
                var s = _v.Stops[i];
                var t = _stars[i];
                bool there = s.HasStar && s.StarFor > 0f;
                if (t.gameObject.activeSelf != there) t.gameObject.SetActive(there);
                if (!there) continue;
                bool flung = _v.Place == Place.Launch && _v.Here == i;
                float near = i == _v.Here && _v.Place == Place.Planet ? 1f - Mathf.Clamp01(((s.StarAt - _v.At).magnitude - 3f) / 9f) : 0f, time = Time.time;
                var to = _camera.transform.position - s.StarAt;
                to -= s.StarUp * Vector3.Dot(to, s.StarUp);
                var look = Quaternion.LookRotation(to.sqrMagnitude > 0.01f ? -to : Globe.Side(s.StarUp), s.StarUp);
                float sway = flung ? _spin * 1400f * Mathf.Exp(-_spin * 1.2f) : 16f * Mathf.Sin(time * 1.7f + i) + near * 14f * Mathf.Sin(time * 14f);
                t.SetPositionAndRotation(s.StarAt + s.StarUp * (0.22f * Mathf.Sin(time * 2.2f + i)), look * Quaternion.Euler(0f, 0f, sway));
                t.localScale = Vector3.one * (s.Out >= 0 ? 3.5f : 2.5f) * Mathf.Max(0.01f, SpaceHud.Pop(s.StarFor)) * (1f + 0.06f * Mathf.Sin(time * 4.4f) + 0.12f * near);
            }
        }

        // ---- the picture

        void Light(float dt, Vector3 up, Vector3 at)
        {
            _lightUp = Vector3.Slerp(_lightUp, up, 1f - Mathf.Exp(-dt / 0.5f)).normalized;
            var star = at.sqrMagnitude > 1f ? -at.normalized : Vector3.up;
            var to = _camera.transform.position - at;
            var tint = _system != null ? Of(_system.Star) : Color.white;
            var w = new Weather
            {
                Up = _lightUp, Air = 0f, Low = Color.black, High = Color.black, Dip = 0f,
                // from the system's star, but never only from behind: small worlds are lit for whoever stands on them
                Sun = (star * 0.75f + _lightUp * 0.80f + to.normalized * 0.45f).normalized,
                SkyLight = new Color(0.36f, 0.43f, 0.70f), SunLight = Color.Lerp(new Color(0.86f, 0.83f, 0.77f), tint, 0.16f),
            };
            _sky.Watch(0, _camera, w);
            sun.transform.rotation = Quaternion.LookRotation(-(w.Sun + 0.55f * to.normalized).normalized);
            sun.color = w.SunLight;
            RenderSettings.ambientLight = w.SkyLight;
        }

        void Look(float dt)
        {
            bool planet = _v.Place == Place.Planet;
            if (_state == State.Playing)
                _eye.To(_v.Place == Place.Warp ? VoyageCamera.Shot.Warp : _v.Place == Place.Launch ? _v.To < 0 ? VoyageCamera.Shot.Away : VoyageCamera.Shot.Launch : !planet ? VoyageCamera.Shot.Space : _v.Him.Going == Going.Jet ? VoyageCamera.Shot.Fly : VoyageCamera.Shot.Foot);
            if (Pictured.HasValue) _eye.To(Pictured.Value, true);
            float quick = _v.Place == Place.Warp ? Mathf.InverseLerp(100f, Voyage.Fastest, _v.Speed) : Mathf.InverseLerp(Voyage.Cruise * 0.6f, Voyage.Cruise * 2.6f, _v.Speed), slope = planet ? _v.Him.Going == Going.Jet ? _v.Him.Jet.Slope : Mathf.Clamp(_v.Him.Rise * 0.02f, -0.3f, 0.3f) : 0f;
            _eye.Follow(dt, _feet + _facing * Vector3.up * 1.35f, _v.Ahead, _v.Up, planet ? _v.Stop.Radius : 0f, planet ? _v.Him.Altitude : 0f, _v.Lean, slope, quick, _v);
            Light(dt, _v.Up, _v.At);
        }

        void BeforeCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam != _camera) return;
            _sky.Before(cam);
            foreach (var w in _worlds) w.Face(cam);
        }

        void LateUpdate()
        {
            bool map = _state == State.Map, here = _v != null && !map;
            _view.Root.gameObject.SetActive(here);
            _sunBall.gameObject.SetActive(here);
            foreach (var w in _worlds) w.Show(here);
            _fx.Begin(_camera);
            if (map) _map.Draw(_fx, _progress);
            if (here)
            {
                for (int i = 0; i < _worlds.Count; i++) _worlds[i].Draw(_camera, _view.Middle, i == _v.Here);
                var c = Of(_system.Star);
                float r = _system.StarRadius;
                // its light round it (behind the ball: nothing cuts through it), its white heart before it
                var toEye = _camera.transform.position.normalized;
                _fx.Face(SpaceFx.Shape.Soft, -toEye * r, r * 9f, new Color(c.r, c.g, c.b, 0.45f), true);
                _fx.Face(SpaceFx.Shape.Soft, -toEye * r, r * 5f, new Color(c.r, c.g, c.b, 0.70f), true);
                _fx.Face(SpaceFx.Shape.Soft, toEye * r * 1.7f, r * 2.1f, new Color(1f, 0.97f, 0.88f, 0.75f), true);
                Far();
                var s = _v.Stop;
                if (_v.Place == Place.Planet)
                {
                    float over = _v.Him.Clearance;
                    _fx.Shadow(s.At, s.Radius, s.Ground, _v.Him.Up, _v.Him.Ahead, 1.7f + 0.05f * over, 0.50f * Mathf.Clamp01(1.25f - over / 22f), 0f, SpaceFx.Shape.Soft);
                }
                for (int i = 0; i < _stars.Count; i++)
                {
                    var q = _v.Stops[i];
                    if (!q.HasStar || q.StarFor <= 0f) continue;
                    _fx.Face(SpaceFx.Shape.Soft, q.StarAt, 6.5f + 0.6f * Mathf.Sin(Time.time * 3f), new Color(1f, 0.80f, 0.40f, 0.50f), true);
                    _fx.Shadow(q.At, q.Radius, q.Ground, q.StarUp, Globe.Side(q.StarUp), 2.6f, 0.38f, 0f, SpaceFx.Shape.Soft);
                }
                for (int i = 0; i < _v.Bits.Count; i++)
                {
                    var (at, there) = _v.Bits[i];
                    if (!there || (at - _feet).sqrMagnitude > 90f * 90f) continue;
                    float beat = Mathf.Sin(Time.time * 3.1f - i * 0.55f);
                    _fx.Face(SpaceFx.Shape.Star, at, 0.72f + 0.10f * beat, new Color(1f, 0.86f, 0.44f, 1f), false, 0.35f * beat);
                    _fx.Face(SpaceFx.Shape.Soft, at, 1.7f, new Color(1f, 0.78f, 0.38f, 0.32f), true);
                }
                _view.Flames(_fx, Mathf.Min(Time.deltaTime, 0.05f), _v.Way, _v.Place == Place.Planet && _v.Him.Clearance < 9f);
            }
            _fx.End(_camera, 0);
        }

        /// <summary>What there is to go to: the other stars in the sky, gold where he has found everything; a glint where a planet lies that he doesn't know; and, from star to star, the light going by.</summary>
        void Far()
        {
            var eye = _camera.transform.position;
            float t = Time.time;
            foreach (var d in _v.Doors)
            {
                var c = Of(_galaxy.All[d.system].Star);
                float to = _v.Toward == d.system && _v.Place == Place.Warp ? 1f + 1.6f * _v.Along : 1f, beat = 1f + 0.06f * Mathf.Sin(t * 1.3f + d.system);
                var at = eye + d.way * 1500f;
                _fx.Face(SpaceFx.Shape.Soft, at, 300f * to * beat, new Color(c.r, c.g, c.b, 0.36f), true);
                _fx.Face(SpaceFx.Shape.Soft, at, 112f * to, new Color(c.r, c.g, c.b, 0.85f), true);
                if (d.whole) _fx.Face(SpaceFx.Shape.Star, at, 58f, Gold, false, 0.2f * Mathf.Sin(t + d.system));
                else _fx.Face(SpaceFx.Shape.Soft, at, 54f * to, Color.white, true);
            }
            int calls = _since > 20f && _v.Place is Place.Planet or Place.Space ? _v.Nearest(_v.At, true) : -1;
            for (int i = 0; i < _v.Stops.Count; i++)
            {
                var s = _v.Stops[i];
                if (s.Found) continue;
                var to = eye - s.At;
                float d = to.magnitude, a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(50f, 170f, d - s.Radius));
                if (a <= 0f) continue;
                // (where the star's light falls on it, on the side one sees)
                var at = s.At + (to / d * 0.9f - s.At.normalized * 0.7f).normalized * (s.Radius + 1.5f);
                float beat = 0.5f + 0.5f * Mathf.Sin(t * 1.5f + i * 2.1f), call = i == calls ? Mathf.Repeat(_since - 20f, 6f) : 9f, size = d * (0.011f + 0.006f * beat * beat + (call < 2f ? 0.016f * (1f - call / 2f) : 0f));
                var c = _worlds[i].Glint;
                _fx.Face(SpaceFx.Shape.Soft, at, size * 3.6f, new Color(c.r, c.g, c.b, 0.42f * a), true);
                _fx.Face(SpaceFx.Shape.Soft, at, size * 1.3f, new Color(1f, 1f, 1f, a), true);
                if (call < 2f) _fx.Face(SpaceFx.Shape.Ring, at, d * 0.10f * call, new Color(c.r, c.g, c.b, 0.7f * (1f - call / 2f)), true);
            }
            float rush = Mathf.InverseLerp(120f, 420f, _v.Speed);
            if (rush <= 0f || _v.Place != Place.Warp) return;
            var way = _v.Way.normalized;
            var side = Globe.Side(way);
            var up = Vector3.Cross(way, side);
            for (int i = 0; i < 64; i++)
            {
                float turn = i * 2.39996f, wide = 5f + i * 7 % 17 * 1.9f, along = Mathf.Repeat(i * 53.7f - _rushed, 300f) - 60f, longs = 5f + _v.Speed * 0.045f;
                var from = _feet + way * along + (side * Mathf.Cos(turn) + up * Mathf.Sin(turn)) * wide;
                float fade = rush * Mathf.Clamp01((240f - along) / 60f);
                var c = Color.Lerp(new Color(0.62f, 0.78f, 1f), Color.white, i % 5 * 0.2f);
                _fx.Beam(from, from + way * longs, 0.16f + 0.010f * wide, new Color(c.r, c.g, c.b, 0f), new Color(c.r, c.g, c.b, 0.75f * fade), true);
            }
        }

        // ---- the screen

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || PerfSwitches.Get("hud") == "0") return;
            float w = GameHud.Begin(), t = Time.unscaledTime, left = Mathf.Max(430f, w * 0.27f);
            _hud.Begin(w);
            bool service = MotionSystem.Instance != null && MotionSystem.Instance.IsConnected;
            if (_state == State.Title)
            {
                _hud.Title(_time, 0f);
                if (_time > 0.7f) _hud.Gate(_body, left, 800f, t, 1.1f, Mathf.Clamp01((_time - 0.7f) * 3f));
            }
            else if (_state == State.Playing && _v != null)
            {
                if (_time < 0.8f && _v.Place == Place.Planet && _progress.Found <= 1) _hud.Title(3f, _time / 0.6f);
                _hud.Planets(_v, i => _worlds[i].Tint, Mathf.Clamp01(_tell * 1.6f), Mathf.Min(Time.deltaTime, 0.05f));
                bool nobody = _in.Quiet > 2.5f && service && !Autoplay && Instead == null;
                if (nobody) _hud.Gate(_body, w * 0.5f, 820f, t, 1f);
                // what to do, till it has been done once: run; later, once, the wings
                else if (!_ran && _time > 1.4f && _wait > 0.6f) _hud.Do(false, w * 0.24f, 760f, t, 1f, Mathf.Clamp01((_wait - 0.6f) * 3f));
                else if (_ran && !_flew && _wait > 1.2f) _hud.Do(true, w * 0.24f, 760f, t, 1f, Mathf.Clamp01((_wait - 1.2f) * 3f));
            }
            _hud.Cover(_cover);
            _hud.Draw(GUI.matrix);
        }

        // ---- the box

        void KeepPace()
        {
            if (!Application.isMobilePlatform || PerfSwitches.Get("fps") != "") return;
            BoxGraphics.FpsSetElsewhere = true;
            float now = Time.unscaledTime;
            if (_in.Quiet < 1f || Keyboard.current != null && Keyboard.current.anyKey.isPressed || Autoplay) _busyAt = now;
            int fps = now - _busyAt > 30f && _state == State.Title ? 10 : now - _busyAt > 3f ? 30 : 60;
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }
    }
}
