using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoveIt.Games.Blade
{
    /// <summary>
    /// Dueli! (2026-12-16): a duel after Wii Sports Resort's Swordplay, bare bones (docs/wii-sword.md "Dueli!"). The rules are
    /// <see cref="BladeDuel"/>, the person's side is read from the camera by <see cref="BladeReader"/> (or the keys), the
    /// computer is a <see cref="BladeCpu"/> from <see cref="BladeRoster"/>. Drawn with primitives (<see cref="BladeView"/>):
    /// the round platform over the water, two duellists; the person's sword is their hand every frame (Wii's MotionPlus sword:
    /// <see cref="BladeReader.PoseAt"/>), the computer's posed from what it does; the camera behind the person's see-through
    /// duellist as Wii's. A plain screen: the rounds, the clock, what happened. No art, sounds, menus or music yet.
    /// </summary>
    public sealed class BladeGame : MonoBehaviour
    {
        [SerializeField] Material playerBody, opponentBody, sword, platform, edge, water;

        /// <summary>The person's side plays itself (PerfLab autoplay=1, the P key, tests).</summary>
        public static bool Autoplay;
        /// <summary>Tests: the opponent the scene starts against (-1 = the first, or PerfLab's opponent=).</summary>
        public static int StartOpponent = -1;

        public BladeDuel Duel { get; private set; }
        public int Opponent { get; private set; }
        public BladeReader Reader => _reader;
        public BladeCpu Cpu => _cpu;
        /// <summary>Cuts the camera has read since the scene started (tests).</summary>
        public int CameraCuts { get; private set; }
        public string InputSource { get; private set; } = "";
        /// <summary>Tests: the person's side holds this, whatever the camera or keys say.</summary>
        public DuelInput? HeldForTests;
        /// <summary>The duel stands still: the camera is on and the person isn't (or only just) in front of it.</summary>
        public bool Waiting { get; private set; }

        readonly BladeReader _reader = new BladeReader();
        BladeCpu _cpu;
        BladePerson _self;
        readonly List<string> _log = new List<string>();
        readonly BladeView[] _views = new BladeView[2];
        /// <summary>The person's sword as drawn this frame (from the camera), null when the keys or the game itself play.</summary>
        SwordPose? _held;
        Camera _camera;
        Vector3 _camAt, _lookAt;
        bool _details, _lab, _byCamera;
        float _seenAt = -10f, _seenSince = -1f, _banner;
        string _bannerText = "";
        int _seed = 1;
        GUIStyle _big, _small, _mid;

        const float LostAfter = 0.8f, StepsInFor = 0.7f;

        static string T(string sq, string en) => CommonStrings.Albanian ? sq : en;

        void Start()
        {
            useGUILayout = false;
            _lab = PerfSwitches.Get("autoplay") == "1";
            Autoplay |= _lab;
            _details = PerfSwitches.Get("hud") == "full";
            int.TryParse(PerfSwitches.Get("opponent"), out int fromLab);
            _camera = Camera.main;
            if (_camera != null) _camera.fieldOfView = 48f;
            BuildWorld();
            _views[0] = new BladeView("You", playerBody, sword, fists: true);
            _views[1] = new BladeView("Opponent", opponentBody, sword);
            GameAudio.StopMusic();  // Wii's duels have no melody
            NewMatch(StartOpponent >= 0 ? StartOpponent : Mathf.Clamp(fromLab, 0, BladeRoster.Opponents.Length - 1));
        }

        public void NewMatch(int opponent)
        {
            Opponent = Mathf.Clamp(opponent, 0, BladeRoster.Opponents.Length - 1);
            Duel = new BladeDuel();
            Duel.OnEvent += OnDuelEvent;
            _cpu = new BladeCpu(BladeRoster.Opponents[Opponent].Clone(), 1, _seed++);
            _self = new BladePerson(BladePerson.Styles["good"], 0, _seed++);
            _reader.Reset();
            _log.Clear();
            Banner(T("Raundi 1", "Round 1"));
            foreach (var v in _views) v?.Reset();
        }

        void OnDestroy()
        {
            if (_lab) Autoplay = false;
            BoxGraphics.FpsSetElsewhere = false;
            foreach (var v in _views) v?.Destroy();
        }

        public BladeView View(int i) => _views[i];

        /// <summary>On the box it keeps its 60 frames a second while someone duels (the sword follows the hand closer); with
        /// nobody there it rests at 30 (as Boks!).</summary>
        void KeepPace()
        {
            if (!Application.isMobilePlatform || PerfSwitches.Get("fps") != "") return;
            BoxGraphics.FpsSetElsewhere = true;
            int fps = Waiting && Time.unscaledTime - _seenAt > 10f ? 30 : 60;
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }

        void Update()
        {
            KeepPace();
            if (GameNavigation.HandleCommonKeys()) return;
            if (RemoteInput.BackNotBackspace && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Menu")
            {
                GameNavigation.BackToMenu();
                return;
            }
            var kb = Keyboard.current;
            if (kb != null)
            {
                for (int i = 0; i < BladeRoster.Opponents.Length; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame) NewMatch(i);
                if (kb.pKey.wasPressedThisFrame) Autoplay = !Autoplay;
                if (kb.hKey.wasPressedThisFrame) _details = !_details;
            }
            // how far ahead the sword is drawn, to compare on the TV (without a camera the arrow turns the guard)
            if ((Application.isMobilePlatform || _byCamera) && RemoteInput.Up) HandAhead.Next();
            if (Duel.Phase == DuelPhase.Over && (RemoteInput.Confirm || kb != null && kb.nKey.wasPressedThisFrame))
                NewMatch(Duel.Winner == 0 ? (Opponent + 1) % BladeRoster.Opponents.Length : Opponent);

            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            ReadPerson(dt);
            if (!Waiting)
            {
                _cpu.Think(Duel, dt);
                Duel.Step(dt);
            }
            _banner -= Time.unscaledDeltaTime;
            Draw(dt);
        }

        /// <summary>The person's side: the game itself, the camera, or the keyboard and remote.</summary>
        void ReadPerson(float dt)
        {
            var me = Duel.Duellists[0];
            Waiting = false;
            _held = null;
            if (HeldForTests.HasValue)
            {
                InputSource = "test";
                me.Input = HeldForTests.Value;
                return;
            }
            if (Autoplay)
            {
                InputSource = "autoplay";
                _self.Think(Duel, dt);
                return;
            }
            var body = MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null;
            float clock = Time.unscaledTime;
            bool seen = body != null && body.IsTracking;
            _byCamera |= seen || MotionSystem.Instance != null && MotionSystem.Instance.IsConnected;
            if (seen)
            {
                if (_seenSince < 0f || clock - _seenAt > LostAfter) _seenSince = clock;
                _seenAt = clock;
                Waiting = clock - _seenSince < StepsInFor;
                InputSource = "camera";
                if (_reader.Read(body, Time.unscaledTimeAsDouble))
                {
                    foreach (var c in _reader.Cuts)
                    {
                        CameraCuts++;
                        bool started = Duel.StartCut(0, c.Cut);
                        Debug.Log($"[Blade] cut {(c.Hand < 0 ? "L" : c.Hand > 0 ? "R" : "both")} way {c.Cut.Angle:0} speed {c.Cut.Speed:0.0}" +
                                  $"{(c.Cut.Reaches ? "" : " (past)")}{(started ? "" : " (not now)")}");
                    }
                    if (_reader.Current.HasValue) Duel.Refine(0, _reader.Current.Value.Cut);
                }
                me.Input = new DuelInput
                {
                    Guard = _reader.Guard, GuardAngle = _reader.GuardAngle, Hand = _reader.SwordAt,
                    SwordAngle = _reader.SwordAngle, SwordShown = _reader.SwordShown,
                };
                _held = _reader.PoseAt(Time.unscaledTimeAsDouble, dt);
                return;
            }
            if (_byCamera)
            {
                // lost for a moment: the sword stays where it was; for longer (or nobody has come yet), the duel waits
                InputSource = "camera";
                Waiting = clock - _seenAt > LostAfter;
                _held = _reader.PoseAt(Time.unscaledTimeAsDouble, dt);
                if (Waiting && CutKey(out _)) _byCamera = false;
                return;
            }
            InputSource = "keys";
            Keys(me);
        }

        /// <summary>A cut on the keys: A ← (a slash to the left), D →, S a chop down, Q ↙, E ↘, W an up-cut; Shift light.</summary>
        static bool CutKey(out Vector2 way)
        {
            way = Vector2.zero;
            var kb = Keyboard.current;
            if (kb == null) return false;
            if (kb.aKey.wasPressedThisFrame) way = Vector2.left;
            else if (kb.dKey.wasPressedThisFrame) way = Vector2.right;
            else if (kb.sKey.wasPressedThisFrame) way = Vector2.down;
            else if (kb.qKey.wasPressedThisFrame) way = new Vector2(-1f, -1f);
            else if (kb.eKey.wasPressedThisFrame) way = new Vector2(1f, -1f);
            else if (kb.wKey.wasPressedThisFrame) way = Vector2.up;
            return way != Vector2.zero;
        }

        /// <summary>Without a camera: G held = the guard, upright unless ↑ (level: stops chops), → (rising to the right) or ←
        /// (rising to the left); the cut keys; the remote's OK = a chop.</summary>
        void Keys(Duellist me)
        {
            var kb = Keyboard.current;
            var input = DuelInput.Holding(new Vector2(0.3f, -0.4f), 60f);
            if (kb != null && kb.gKey.isPressed)
            {
                float angle = 90f;
                if (kb.upArrowKey.isPressed) angle = 0f;
                else if (kb.rightArrowKey.isPressed) angle = 45f;
                else if (kb.leftArrowKey.isPressed) angle = 135f;
                input = DuelInput.Guarding(angle);
            }
            me.Input = input;
            bool light = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            if (CutKey(out var way)) Duel.StartCut(0, Cut.Of(way, light ? 6f : 14f));
            else if (RemoteInput.Confirm && Duel.Phase == DuelPhase.Fighting) Duel.StartCut(0, Cut.Of(Vector2.down, 14f));
        }

        void OnDuelEvent(DuelEvent e)
        {
            switch (e.Kind)
            {
                case DuelEventKind.RoundStart:
                    Banner(Duel.Final ? T("Finalja!", "Final!") : T($"Raundi {e.Round}", $"Round {e.Round}"));
                    break;
                case DuelEventKind.Fight: Banner(T("Lufto!", "Fight!")); break;
                case DuelEventKind.Blocked: Banner(e.Duellist == 0 ? T("U bllokua!", "Blocked!") : T("E bllokove!", "You blocked it!")); break;
                case DuelEventKind.Hit:
                    if (e.Class == 3 || e.Counter) Banner(e.Duellist == 0 ? T("Goditje e fortë!", "Big hit!") : T("Të goditi!", "Hit!"));
                    _views[1 - e.Duellist].Struck(e.Class);
                    break;
                case DuelEventKind.Clash: Banner(T("Shpatat u përplasën!", "Clash!")); break;
                case DuelEventKind.RingOut: Banner(T("Në ujë!", "Splash!")); break;
                case DuelEventKind.TimeUp: Banner(T("Koha!", "Time!")); break;
                case DuelEventKind.RoundDrawn: Banner(T("Barazim", "Draw")); break;
                case DuelEventKind.MatchWon: Banner(e.Duellist == 0 ? T("Fitove!", "You win!") : T("Humbe", "You lose")); break;
                case DuelEventKind.MatchDrawn: Banner(T("Barazim", "Draw")); break;
            }
            if (e.Kind != DuelEventKind.Edge) _log.Add(e.ToString());
            if (_log.Count > 9) _log.RemoveAt(0);
        }

        void Banner(string text)
        {
            _bannerText = text;
            _banner = 1.4f;
        }

        // ---- drawing: primitives

        void BuildWorld()
        {
            var top = BladeView.Primitive(PrimitiveType.Cylinder, transform, platform);
            top.name = "Platform";
            top.localPosition = new Vector3(0f, -0.3f, 0f);
            top.localScale = new Vector3(BladeRules.PlatformRadius * 2f, 0.3f, BladeRules.PlatformRadius * 2f);
            var rim = BladeView.Primitive(PrimitiveType.Cylinder, transform, edge);
            rim.name = "Rim";
            rim.localPosition = new Vector3(0f, -0.31f, 0f);
            rim.localScale = new Vector3(BladeRules.PlatformRadius * 2f + 0.08f, 0.3f, BladeRules.PlatformRadius * 2f + 0.08f);
            var middle = BladeView.Primitive(PrimitiveType.Cylinder, transform, water);
            middle.name = "Middle";
            middle.localPosition = new Vector3(0f, 0.005f, 0f);
            middle.localScale = new Vector3(1.2f, 0.005f, 1.2f);
            var sea = BladeView.Primitive(PrimitiveType.Quad, transform, water);
            sea.name = "Water";
            sea.localPosition = new Vector3(0f, -0.7f, 0f);
            sea.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sea.localScale = new Vector3(120f, 120f, 1f);
        }

        void Draw(float dt)
        {
            float step = Waiting ? 0f : dt;
            for (int i = 0; i < 2; i++) _views[i].Draw(Duel.Duellists[i], step, i == 0 ? _held : null);
            if (_camera == null) return;
            // Wii's view: behind the person's see-through duellist and a little above, the other big in front
            var me = Duel.Duellists[0];
            var other = Duel.Duellists[1];
            var p = BladeView.World(me.Position);
            var o = BladeView.World(other.Position);
            var face = new Vector3(me.Facing.x, 0f, me.Facing.y);
            var right = new Vector3(face.z, 0f, -face.x);
            // high enough that the person's head sits below the other's chest: its whole guard and tell in view (Wii's)
            var at = p - face * 2.6f + right * 0.3f + Vector3.up * 2.9f;
            var look = o + Vector3.up * 0.95f;
            if (me.Stance == Stance.Falling || other.Stance == Stance.Falling)
            {
                // a ring-out from the side, a little higher
                var mid = (p + o) * 0.5f;
                at = mid + right * 4.5f + Vector3.up * 2.6f - face * 1f;
                look = mid + Vector3.up * 0.2f;
            }
            float k = _camAt == Vector3.zero ? 1f : 1f - Mathf.Exp(-dt * 6f);
            _camAt = Vector3.Lerp(_camAt, at, k);
            _lookAt = Vector3.Lerp(_lookAt == Vector3.zero ? look : _lookAt, look, k);
            _camera.transform.position = _camAt;
            _camera.transform.LookAt(_lookAt);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || Duel == null) return;
            float s = Screen.height / 1080f;
            if (_big == null)
            {
                _big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                _mid = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                _small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft };
            }
            _big.fontSize = Mathf.RoundToInt(86 * s);
            _mid.fontSize = Mathf.RoundToInt(40 * s);
            _small.fontSize = Mathf.RoundToInt(22 * s);
            var style = BladeRoster.Opponents[Opponent];
            float w = Screen.width;

            Label(new Rect(40 * s, 24 * s, 600 * s, 60 * s), T("Ti", "You") + "  " + Dots(Duel.Duellists[0].Wins), _mid, TextAnchor.MiddleLeft);
            Label(new Rect(w - 640 * s, 24 * s, 600 * s, 60 * s), Dots(Duel.Duellists[1].Wins) + "  " + style.Name, _mid, TextAnchor.MiddleRight);
            string clock = Duel.Phase == DuelPhase.Fighting ? Mathf.CeilToInt(Mathf.Max(0f, Duel.Clock)).ToString() : "";
            Label(new Rect(w * 0.5f - 200 * s, 20 * s, 400 * s, 70 * s), clock, _mid, TextAnchor.MiddleCenter);
            Label(new Rect(w * 0.5f - 200 * s, 78 * s, 400 * s, 40 * s),
                Duel.Final ? T("Finalja", "Final") : T($"Raundi {Duel.Round}", $"Round {Duel.Round}"), _small, TextAnchor.MiddleCenter);
            if (_banner > 0f)
                Label(new Rect(0f, Screen.height * 0.3f, w, 140 * s), _bannerText, _big, TextAnchor.MiddleCenter);
            if (Duel.Duellists[0].Near && Duel.Phase == DuelPhase.Fighting)
                Label(new Rect(0f, Screen.height * 0.78f, w, 70 * s), T("Kujdes: buza!", "Watch out: the edge!"), _mid, TextAnchor.MiddleCenter);
            if (Waiting)
                Label(new Rect(0f, Screen.height * 0.45f, w, 90 * s), T("Dil para kamerës", "Step in front of the camera"), _mid, TextAnchor.MiddleCenter);
            if (Duel.Phase == DuelPhase.Over)
                Label(new Rect(0f, Screen.height * 0.62f, w, 60 * s), T("OK: duel tjetër", "OK: next duel"), _mid, TextAnchor.MiddleCenter);

            string help = InputSource == "keys"
                ? T("G + shigjetat: mbroju · A D S Q E W: prit · P: luan vetë · H: detaje · 1-6: kundërshtari",
                    "G + arrows: guard · A D S Q E W: cut · P: plays itself · H: details · 1-6: opponent")
                : InputSource == "camera"
                    ? T("Dy duart lart e larg: mbrohu · tunde një dorë (ose të dyja bashkë) shpejt: godit",
                        "Both hands up and apart: guard · swing one hand (or both together) fast: cut")
                    : "";
            Label(new Rect(30 * s, Screen.height - 50 * s, w - 60 * s, 40 * s), help, _small, TextAnchor.MiddleLeft);

            if (!_details) return;
            var me = Duel.Duellists[0];
            var cpu = Duel.Duellists[1];
            string text = $"{InputSource}  you: {me.Stance} r {me.FromMiddle:0.00} m  guard {(me.Stance == Stance.Guard ? me.GuardAngle.ToString("0") : "-")}  " +
                          $"them: {cpu.Stance} r {cpu.FromMiddle:0.00} m guard {(cpu.Stance == Stance.Guard ? cpu.GuardAngle.ToString("0") : "-")}  gap {Duel.Gap:0.00}\n" +
                          $"{style.Name} (Wii's rank {style.Rank}): tell {style.Tell:0.00} s, defends {style.DefendRate:0.00}, counters {style.CounterRate:0.00}; " +
                          $"attacks {_cpu.Attacks}, defended {_cpu.Defended}, counters {_cpu.Counters}\n";
            if (InputSource == "camera")
                text += $"reader: guard {_reader.Guard} {_reader.GuardAngle:0}  sword {(_reader.TwoHanded ? "both" : _reader.SwordHand < 0 ? "L" : "R")} {_reader.SwordAngle:0} shown {_reader.SwordShown:0.0}  cut {(_reader.Current.HasValue ? _reader.Current.Value.Cut.Angle.ToString("0") : "-")}  " +
                        $"hands L {_reader.Left.Speed:0.0} R {_reader.Right.Speed:0.0} tl/s  cuts {CameraCuts}  jumps {_reader.Jumps}\n";
            text += string.Join("\n", _log);
            Label(new Rect(30 * s, 130 * s, w * 0.7f, Screen.height * 0.6f), text, _small, TextAnchor.UpperLeft);
        }

        static string Dots(int wins) => new string('●', wins) + new string('○', Mathf.Max(0, BladeRules.RoundsToWin - wins));

        static void Label(Rect r, string text, GUIStyle style, TextAnchor anchor)
        {
            style.alignment = anchor;
            var shadow = r;
            shadow.x += 2f;
            shadow.y += 2f;
            var c = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.Label(shadow, text, style);
            GUI.color = c;
            GUI.Label(r, text, style);
        }
    }

    /// <summary>
    /// A duellist as drawn: a capsule body and a ball head on the floor at its place, facing the other, and its sword (in its
    /// own frame: x its right, y up, z toward the other). A person's sword is their hand, every frame (<see cref="SwordPose"/>:
    /// 1:1 as Wii's MotionPlus sword; knocked back for a moment when blocked, with their fists); else it's held as the stance
    /// has it: in a stance where the hand is, across in a guard, drawn back the other way in a wind-up (the tell), sweeping
    /// through a cut, knocked back in a recoil, low when hurt; dropping into the water when it falls.
    /// </summary>
    public sealed class BladeView
    {
        readonly Transform _root, _body, _head, _sword, _fist, _otherFist;
        Vector3 _hand = new Vector3(0.2f, 1f, 0.3f), _dir = new Vector3(0f, 0.5f, 1f);
        float _struck, _strength;

        const float Shoulders = 1.12f, Scale = 0.32f;
        /// <summary>A person's hand (torso lengths) on the duellist: this many metres a torso length, held this far in front
        /// of the body and further by the arm's reach toward the other.</summary>
        const float HeldScale = 0.4f, HeldFront = 0.12f, HeldReach = 0.38f;
        /// <summary>A blocked person's sword is knocked back this long (s) before it's back in the hand.</summary>
        const float KnockSeconds = 0.35f;

        public Transform Root => _root;
        public Transform Sword => _sword;

        public BladeView(string name, Material body, Material blade, bool fists = false)
        {
            _root = new GameObject(name).transform;
            _body = Primitive(PrimitiveType.Capsule, _root, body);
            _body.localPosition = new Vector3(0f, 0.62f, 0f);
            _body.localScale = new Vector3(0.44f, 0.5f, 0.36f);
            _head = Primitive(PrimitiveType.Sphere, _root, body);
            _head.localPosition = new Vector3(0f, 1.36f, 0f);
            _head.localScale = Vector3.one * 0.36f;
            _sword = new GameObject("Sword").transform;
            _sword.SetParent(_root, false);
            var bladePart = Primitive(PrimitiveType.Cube, _sword, blade);
            bladePart.localPosition = new Vector3(0f, 0f, BladeRules.BladeLength * 0.5f);
            bladePart.localScale = new Vector3(0.03f, 0.07f, BladeRules.BladeLength);
            var hilt = Primitive(PrimitiveType.Cube, _sword, body);
            hilt.localPosition = new Vector3(0f, 0f, -BladeRules.PommelLength * 0.5f);
            hilt.localScale = new Vector3(0.05f, 0.05f, BladeRules.PommelLength);
            var cross = Primitive(PrimitiveType.Cube, _sword, blade);
            cross.localScale = new Vector3(0.22f, 0.04f, 0.04f);
            if (!fists) return;
            _fist = Primitive(PrimitiveType.Sphere, _root, body);
            _fist.name = "Fist";
            _fist.localScale = Vector3.one * 0.11f;
            _otherFist = Primitive(PrimitiveType.Sphere, _root, body);
            _otherFist.name = "OtherFist";
            _otherFist.localScale = Vector3.one * 0.11f;
        }

        public static Vector3 World(Vector2 p) => new Vector3(p.x, 0f, p.y);

        public static Transform Primitive(PrimitiveType type, Transform parent, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        public void Reset() { _struck = 0f; }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root.gameObject);
        }

        /// <summary>A hit: the body jolts by its class.</summary>
        public void Struck(int cls)
        {
            _struck = 1f;
            _strength = cls / 3f;
        }

        Vector3 Local(Vector2 hand) => new Vector3(hand.x * Scale, Shoulders + hand.y * Scale, 0.32f);

        /// <summary>Where a person's hand (torso lengths about the shoulders) is on the duellist.</summary>
        static Vector3 Held(Vector2 hand, float reach) =>
            new Vector3(hand.x * HeldScale, Shoulders + hand.y * HeldScale, HeldFront + HeldReach * reach);

        public void Draw(Duellist d, float dt, SwordPose? held = null)
        {
            var at = World(d.Position);
            float lean = 0f;
            if (d.Stance == Stance.Falling)
            {
                float t = d.Clock;
                at.y = -4.9f * t * t;
                lean = Mathf.Min(70f, t * 160f);
            }
            _root.position = at;
            var face = new Vector3(d.Facing.x, 0f, d.Facing.y);
            if (face.sqrMagnitude > 1e-6f) _root.rotation = Quaternion.LookRotation(face) * Quaternion.Euler(-lean, 0f, 0f);
            _struck = Mathf.MoveTowards(_struck, 0f, dt * 4f);
            float jolt = _struck * (0.4f + _strength);
            _body.localRotation = Quaternion.Euler(-18f * jolt - (d.Stance == Stance.Hurt ? 8f : 0f), 0f, 0f);
            _head.localPosition = new Vector3(0f, 1.36f - 0.06f * jolt, -0.12f * jolt);

            if (held.HasValue && d.Stance != Stance.Falling)
            {
                // the person's own sword: where their hand is, now (the reader has smoothed it on the camera's clock)
                var h = held.Value;
                var hand = Held(h.Hilt, h.Reach);
                var dir = h.Blade;
                // a blocked cut: knocked back up over the shoulder for a moment (Wii's "attack mistake"), then the hand has it
                if ((d.Stance == Stance.Recoil || d.Stance == Stance.Clash) && d.Clock < KnockSeconds)
                {
                    float side = d.Cut.Way.x >= 0f ? 1f : -1f;
                    float w = 1f - d.Clock / KnockSeconds;
                    w *= w;
                    hand = Vector3.Lerp(hand, new Vector3(0.25f * side, Shoulders + 0.25f, 0.05f), w);
                    dir = Vector3.Slerp(dir, new Vector3(0.4f * side, 1f, -0.6f).normalized, w);
                }
                _hand = hand;
                _dir = dir.normalized;
                if (_fist != null)
                {
                    _fist.gameObject.SetActive(true);
                    _otherFist.gameObject.SetActive(true);
                    _fist.localPosition = _hand;
                    _otherFist.localPosition = h.Guard ? Held(h.Other, h.Reach) : Held(h.Other, 0.2f);
                }
            }
            else
            {
                Pose(d, out var hand, out var dir);
                float follow = d.Stance == Stance.Cutting ? 40f : 18f;
                float k = dt <= 0f ? 0f : 1f - Mathf.Exp(-dt * follow);
                _hand = Vector3.Lerp(_hand, hand, k);
                _dir = Vector3.Slerp(_dir, dir.normalized, k);
                if (_fist != null)
                {
                    _fist.gameObject.SetActive(false);
                    _otherFist.gameObject.SetActive(false);
                }
            }
            _sword.localPosition = _hand;
            _sword.localRotation = Quaternion.LookRotation(_dir, Mathf.Abs(Vector3.Dot(_dir, Vector3.up)) < 0.99f ? Vector3.up : Vector3.forward);
        }

        /// <summary>Where the hand holds the sword and where the blade points, in the duellist's own frame.</summary>
        void Pose(Duellist d, out Vector3 hand, out Vector3 dir)
        {
            var forward = new Vector3(0f, 0.15f, 1f).normalized;
            switch (d.Stance)
            {
                case Stance.Guard:
                {
                    float a = d.GuardAngle * Mathf.Deg2Rad;
                    var across = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0.12f).normalized;
                    var middle = d.Index == 0 ? Local(d.Input.Hand) : new Vector3(0f, Shoulders - 0.05f, 0.4f);
                    middle.z = 0.42f;
                    hand = middle - across * 0.45f;
                    dir = across;
                    return;
                }
                case Stance.Windup:
                {
                    // the tell: drawn back the other way from the cut it shows, held
                    var way = new Vector3(d.Cut.ShownWay.x, d.Cut.ShownWay.y, 0f);
                    hand = new Vector3(0f, Shoulders + 0.1f, 0.15f) - way * 0.32f;
                    dir = (-way + Vector3.up * 0.35f + Vector3.back * 0.25f).normalized;
                    return;
                }
                case Stance.Cutting:
                {
                    var way = new Vector3(d.Cut.Way.x, d.Cut.Way.y, 0f);
                    float t = Mathf.Clamp01(d.Clock / (BladeRules.LungeSeconds + 0.15f));
                    float e = 1f - (1f - t) * (1f - t);
                    float th = Mathf.Lerp(-100f, 85f, e) * Mathf.Deg2Rad;
                    dir = forward * Mathf.Cos(th) + way * Mathf.Sin(th);
                    hand = new Vector3(0f, Shoulders, 0.3f) + way * (0.3f * Mathf.Sin(th));
                    return;
                }
                case Stance.Recoil:
                case Stance.Clash:
                {
                    // knocked back up over the shoulder (Wii's "attack mistake")
                    float side = d.Cut.Way.x >= 0f ? 1f : -1f;
                    hand = new Vector3(0.25f * side, Shoulders + 0.25f, 0.05f);
                    dir = new Vector3(0.4f * side, 1f, -0.6f).normalized;
                    return;
                }
                case Stance.Hurt:
                case Stance.Falling:
                    hand = new Vector3(0.28f, Shoulders - 0.4f, 0.2f);
                    dir = new Vector3(0.5f, -0.5f, 0.7f).normalized;
                    return;
                default:
                {
                    // a stance: where its hand is, pointing at the other and up along the arm
                    var h = d.Index == 0 ? d.Input.Hand : new Vector2(0.25f, -0.35f);
                    hand = Local(h);
                    float a = d.Input.SwordAngle * Mathf.Deg2Rad;
                    dir = new Vector3(Mathf.Cos(a) * 0.6f, Mathf.Sin(a) * 0.6f + 0.2f, 1f);
                    return;
                }
            }
        }
    }
}
