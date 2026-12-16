using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// Boks! (2026-12-14): a bout after Wii Sports Boxing, bare bones: the rules are <see cref="RingFight"/>, the person's
    /// side is read from the camera by <see cref="RingReader"/> (or the keyboard) as Wii reads its controllers (rebuilt on
    /// 2026-12-15 on what Dolphin showed: docs/wii-boxing.md), the computer is a <see cref="RingCpu"/>
    /// from <see cref="RingRoster"/>. Drawn with primitives only (a sphere for the head and each glove, capsules for the
    /// body; no arms: the gloves float, like a Mii's), the camera behind the person's see-through boxer as Wii's, kicked when
    /// they're hit, and a plain screen: the gauges, the clock, the count; H (or PerfLab hud=full) adds what the camera reads and
    /// what each punch did. No art, sounds or music yet.
    /// </summary>
    public sealed class RingGame : MonoBehaviour
    {
        [SerializeField] Material playerBody, playerGlove, opponentBody, opponentGlove, floor;

        /// <summary>The person's side plays itself (PerfLab autoplay=1, the P key, tests).</summary>
        public static bool Autoplay;
        /// <summary>Tests: the opponent the scene starts against (-1 = the first).</summary>
        public static int StartOpponent = -1;

        public RingFight Fight { get; private set; }
        public int Opponent { get; private set; }
        public RingReader Reader => _reader;
        /// <summary>The computer's side (its style is its own copy: tests may change it).</summary>
        public RingCpu Cpu => _cpu;
        /// <summary>Punches the camera has read since the scene started (tests).</summary>
        public int CameraPunches { get; private set; }
        public string InputSource { get; private set; } = "";

        readonly RingReader _reader = new RingReader();
        RingCpu _cpu;
        RingPerson _self;
        readonly List<string> _log = new List<string>();
        Camera _camera;
        Vector3 _look, _kick, _kickTo;
        float _roll, _rollTo, _banner;
        bool _details;
        /// <summary>When the camera last showed the person, and since when without a break (unscaled s); whether there's a
        /// camera at work at all.</summary>
        float _seenAt = -10f, _seenSince = -1f;
        bool _byCamera;
        string _bannerText = "";
        int _seed = 1;

        sealed class View
        {
            public Transform Root, Head, Torso, Left, Right, LeftLeg, RightLeg;
            /// <summary>Down, and which way across the screen it fell (+1 = the screen's right).</summary>
            public bool Down;
            public float FallSide;
            /// <summary>The way it falls, in the world, and how far it's thrown.</summary>
            public Vector3 FallWay;
            public float Fallen;
        }

        readonly View[] _views = new View[2];

        static string T(string sq, string en) => CommonStrings.Albanian ? sq : en;

        void Start()
        {
            useGUILayout = false;
            Autoplay |= PerfSwitches.Get("autoplay") == "1";
            _details = PerfSwitches.Get("hud") == "full";
            int.TryParse(PerfSwitches.Get("opponent"), out int fromLab);
            _camera = Camera.main;
            if (_camera != null) _camera.fieldOfView = FieldOfView;
            BuildWorld();
            _views[0] = BuildFighter("You", playerBody, playerGlove);
            _views[1] = BuildFighter("Opponent", opponentBody, opponentGlove);
            NewFight(StartOpponent >= 0 ? StartOpponent : Mathf.Clamp(fromLab, 0, RingRoster.Opponents.Length - 1));
        }

        public void NewFight(int opponent)
        {
            Opponent = Mathf.Clamp(opponent, 0, RingRoster.Opponents.Length - 1);
            Fight = new RingFight();
            Fight.Fighters[0].IsPlayer = true;
            Fight.Fighters[0].Free = true;
            Fight.OnEvent += OnFightEvent;
            _cpu = new RingCpu(RingRoster.Opponents[Opponent].Clone(), 1, _seed++);
            _self = new RingPerson(RingRoster.Player("good"), 0, _seed++);
            _reader.Reset();
            _log.Clear();
            Banner(T("Raundi 1", "Round 1"));
        }

        void OnDestroy() => BoxGraphics.FpsSetElsewhere = false;

        /// <summary>On the box it keeps its 60 frames a second while someone boxes: the gloves are 30 ms closer to the hands than
        /// at 30, and a late frame now and then costs less than that (<see cref="BoxGraphics"/> would go down to 30 for 20 s
        /// after a rough two seconds). With nobody there it rests at 30.</summary>
        void KeepPace()
        {
            if (!Application.isMobilePlatform || PerfSwitches.Get("fps") != "") return;
            BoxGraphics.FpsSetElsewhere = true;
            bool resting = Waiting && Time.unscaledTime - _seenAt > 10f;
            int fps = resting ? 30 : 60;
            if (Application.targetFrameRate != fps) Application.targetFrameRate = fps;
        }

        void Update()
        {
            KeepPace();
            GameNavigation.HandleCommonKeys();
            if (RemoteInput.BackNotBackspace && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Menu")
            {
                GameNavigation.BackToMenu();
                return;
            }
            var kb = Keyboard.current;
            if (kb != null)
            {
                for (int i = 0; i < RingRoster.Opponents.Length; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame) NewFight(i);
                if (kb.pKey.wasPressedThisFrame) Autoplay = !Autoplay;
                if (kb.hKey.wasPressedThisFrame) _details = !_details;
            }
            if (Fight.Phase == FightPhase.Over && RemoteInput.Confirm)
                NewFight(Fight.Winner == 0 ? (Opponent + 1) % RingRoster.Opponents.Length : Opponent);

            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            ReadPerson(dt);
            if (!Waiting)
            {
                _cpu.Think(Fight, dt);
                Fight.Step(dt);
            }
            _banner -= Time.unscaledDeltaTime;
            Draw();
        }

        static readonly int[] Sides = { -1, 1 };

        /// <summary>The bout stands still: the camera is on and the person isn't (or only just) in front of it.</summary>
        public bool Waiting { get; private set; }
        const float LostAfter = 0.8f, StepsInFor = 0.7f;

        /// <summary>Tests: the person's side holds this, whatever the camera or keys say.</summary>
        public FighterInput? HeldForTests;

        /// <summary>The person's side: the game itself, the camera, or the keyboard and remote.</summary>
        void ReadPerson(float dt)
        {
            var me = Fight.Fighters[0];
            Waiting = false;
            if (HeldForTests.HasValue)
            {
                InputSource = "test";
                me.Input = HeldForTests.Value;
                return;
            }
            if (Autoplay)
            {
                InputSource = "autoplay";
                _self.Think(Fight, dt);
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
                double now = Time.unscaledTimeAsDouble;
                if (_reader.Read(body, now))
                {
                    foreach (var p in _reader.Punches)
                    {
                        CameraPunches++;
                        bool flew = Fight.Punch(0, p.Side, p.Kind, p.Strength);
                        var h = _reader.Of(p.Side);
                        Debug.Log($"[Ring] {(p.Side < 0 ? "L" : "R")} {p.Kind} {p.Strength:0.00} from {h.From} at {h.Place}" +
                                  $" speed {h.Closing:0.0}{(flew ? "" : " (not thrown)")}");
                    }
                    foreach (int side in Sides)
                        Fight.Press(0, side, _reader.Force(side), _reader.KindNow(side, me.Glove(side).Kind));
                }
                // every frame, between the camera's samples too: the gloves are the hands
                me.Input = _reader.InputAt(now, Time.unscaledDeltaTime);
                return;
            }
            if (_byCamera)
            {
                // lost for a moment: the gloves stay where they were; for longer (or nobody has come yet), the bout waits
                InputSource = "camera";
                Waiting = clock - _seenAt > LostAfter;
                if (Waiting && PunchKey()) _byCamera = false;
                return;
            }
            InputSource = "keys";
            Keys(me);
        }

        /// <summary>Someone plays with the keys although a camera is on.</summary>
        static bool PunchKey()
        {
            var kb = Keyboard.current;
            return kb != null && (kb.fKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame || kb.uKey.wasPressedThisFrame);
        }

        /// <summary>Without a camera, Wii's controls on keys: the gloves high before the face unless held otherwise (C held: at
        /// the chest; G held: across the belly, the body guard; B held: both low at the waist, the controller flat);
        /// ← → lean, ↓ duck (the dodges); F the left hand's normal jolt, R its big one; J the right's normal, U its big
        /// one (a jab or a straight at the height the hand is held, a hook; low: a body jab, an uppercut); Shift = a light
        /// punch; the remote's OK = a right straight.</summary>
        void Keys(Fighter me)
        {
            var kb = Keyboard.current;
            var guard = RingRules.HighGuard;
            float lean = 0f, down = 0f;
            if (kb != null)
            {
                if (kb.cKey.isPressed) guard = RingRules.ChestGuard;
                if (kb.gKey.isPressed) guard = RingRules.BodyGuard;
                if (kb.bKey.isPressed) guard = RingRules.LowHold;
                if (kb.leftArrowKey.isPressed) lean -= RingRules.MaxLean * 0.8f;
                if (kb.rightArrowKey.isPressed) lean += RingRules.MaxLean * 0.8f;
                if (kb.downArrowKey.isPressed) down = 0.34f;
            }
            var input = FighterInput.Guard(guard);
            input.Lean = lean;
            input.Down = down;
            me.Input = input;
            if (kb == null) return;
            float strength = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed ? 0.35f : 1f;
            bool low = RingRules.IsLow(guard);
            var big = low ? PunchKind.Uppercut : PunchKind.Hook;
            var small = low ? PunchKind.BodyJab : PunchKind.Straight;
            if (kb.fKey.wasPressedThisFrame) Fight.Punch(0, -1, small, strength);
            if (kb.rKey.wasPressedThisFrame) Fight.Punch(0, -1, big, strength);
            if (kb.jKey.wasPressedThisFrame) Fight.Punch(0, 1, small, strength);
            if (kb.uKey.wasPressedThisFrame) Fight.Punch(0, 1, big, strength);
            if (RemoteInput.Confirm && Fight.Phase != FightPhase.Over) Fight.Punch(0, 1, PunchKind.Straight, 1f);  // OK, Enter, Space
        }

        void OnFightEvent(FightEvent e)
        {
            switch (e.Kind)
            {
                case FightEventKind.Thrown:
                    return;
                case FightEventKind.Landed:
                case FightEventKind.Blocked:
                    Feel(e);
                    break;
                case FightEventKind.Knockdown:
                    Banner(e.Fighter == 0 ? T("U rrëzove!", "You're down!") : T("Rrëzim!", "Down!"));
                    break;
                case FightEventKind.Count:
                    Banner(e.Count.ToString());
                    break;
                case FightEventKind.GotUp:
                    Banner(T("Lart!", "Up!"));
                    break;
                case FightEventKind.KnockedOut:
                    Banner(e.Fighter == 1 ? T("NOKAUT! Fitove!", "K.O.! You win!") : T("Nokaut...", "Knocked out..."));
                    break;
                case FightEventKind.RoundStart:
                    Banner(e.Count >= RingRules.Rounds ? T("Raundi i fundit", "Final round") : T($"Raundi {e.Count}", $"Round {e.Count}"));
                    break;
                case FightEventKind.Decision:
                    Banner(e.Fighter < 0 ? T("Barazim", "Draw") : e.Fighter == 0 ? T("Fitove me pikë!", "You win on points!") : T("Humbe me pikë", "You lose on points"));
                    break;
            }
            _log.Add(e.ToString());
            if (_log.Count > 9) _log.RemoveAt(0);
        }

        /// <summary>What a punch does to the view: one that lands on you knocks your head back, one into your gloves a little; a
        /// big one of yours pushes in after it.</summary>
        void Feel(FightEvent e)
        {
            float d = Mathf.Clamp01(0.35f + e.Damage / 12f);
            if (e.Kind == FightEventKind.Blocked)
            {
                if (e.Fighter == 1) _kickTo += new Vector3(0f, 0f, -0.05f);
                return;
            }
            if (e.Fighter == 1)
            {
                _kickTo += new Vector3(e.Punch == PunchKind.Hook ? e.Side * 0.12f : 0f, e.Body ? -0.06f : 0.04f, -0.2f) * d;
                _rollTo += (e.Side > 0 ? 1f : -1f) * (e.Punch == PunchKind.Hook ? 5f : 2f) * d;
            }
            else if (e.Class == HitClass.Big || e.Class == HitClass.Counter) _kickTo += new Vector3(0f, -0.02f, 0.12f);
        }

        void Banner(string text)
        {
            _bannerText = text;
            _banner = 1.6f;
        }

        // ---- drawing: primitives

        void BuildWorld()
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ring.name = "Canvas";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.position = new Vector3(0f, -0.05f, 0f);
            ring.transform.localScale = new Vector3(5f, 0.1f, 5f);
            if (floor != null) ring.GetComponent<Renderer>().sharedMaterial = floor;
            for (int i = 0; i < 4; i++)  // corner posts: something to see the ring's size by
            {
                var post = Primitive(PrimitiveType.Cylinder, null, opponentBody);
                post.name = "Post";
                post.position = new Vector3(i % 2 == 0 ? -2.3f : 2.3f, 0.6f, i < 2 ? -2.3f : 2.3f);
                post.localScale = new Vector3(0.1f, 0.6f, 0.1f);
            }
        }

        View BuildFighter(string name, Material body, Material glove)
        {
            var root = new GameObject(name).transform;
            return new View
            {
                Root = root,
                Head = Primitive(PrimitiveType.Sphere, root, body, Vector3.one * DrawnHead),
                Torso = Primitive(PrimitiveType.Capsule, root, body),
                Left = Primitive(PrimitiveType.Sphere, root, glove, Vector3.one * DrawnGlove),
                Right = Primitive(PrimitiveType.Sphere, root, glove, Vector3.one * DrawnGlove),
                LeftLeg = Primitive(PrimitiveType.Capsule, root, body),
                RightLeg = Primitive(PrimitiveType.Capsule, root, body),
            };
        }

        static Transform Primitive(PrimitiveType type, Transform parent, Material material, Vector3? scale = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            if (material != null) r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.SetParent(parent, false);
            if (scale.HasValue) go.transform.localScale = scale.Value;
            return go.transform;
        }

        void Draw()
        {
            for (int i = 0; i < 2; i++) DrawFighter(Fight.Fighters[i], _views[i], i);
            if (_camera == null) return;
            var me = Fight.Fighters[0];
            float z1 = RingRules.Distance * 0.5f;
            // Wii's view: behind the person's see-through boxer and over its right shoulder, the opponent clear above it, both
            // of the person's gloves in the picture (placed by numbers); it goes with their lean and their duck. While someone
            // is down, higher and further round, over the floor they lie on.
            bool down = me.State != FighterState.Boxing || Fight.Fighters[1].State != FighterState.Boxing;
            var want = down ? new Vector3(0.9f, 2.9f, -2.6f) : new Vector3(0.16f + me.Lean * 0.45f, 2.35f - me.Down * 0.5f, -1.9f);
            var look = down ? new Vector3(0f, 0.6f, 0.45f) : new Vector3(0.02f + me.Lean * 0.1f, 1.3f - me.Down * 0.1f, z1);
            float real = Time.unscaledDeltaTime;
            float ease = 1f - Mathf.Exp(-real * (down ? 2.5f : 14f));
            if (_eye == Vector3.zero) { _eye = want; _look = look; }
            _eye = Vector3.Lerp(_eye, want, ease);
            _look = Vector3.Lerp(_look, look, ease);
            // a blow kicks it and it swings back
            _kick = Vector3.Lerp(_kick, _kickTo, 1f - Mathf.Exp(-real * 40f));
            _roll = Mathf.Lerp(_roll, _rollTo, 1f - Mathf.Exp(-real * 40f));
            _kickTo *= Mathf.Exp(-real * 7f);
            _rollTo *= Mathf.Exp(-real * 7f);
            _camera.transform.position = _eye + _kick;
            _camera.transform.rotation = Quaternion.LookRotation(_look - _eye, Vector3.up) * Quaternion.Euler(_kick.z * 20f, 0f, _roll);
        }

        Vector3 _eye;
        const float FieldOfView = 35f;
        /// <summary>The head's and the gloves' drawn widths: bigger than they're felt (<see cref="RingRules.HeadRadius"/>), so a
        /// glove sinks into what it hits, and reads at a TV's distance.</summary>
        const float DrawnHead = 0.31f, DrawnGlove = 0.2f;

        /// <summary>A fighter's frame in the world: fighter 0 faces +z, fighter 1 faces back at it.</summary>
        static Vector3 World(int i, Vector3 p)
        {
            float half = RingRules.Distance * 0.5f;
            return i == 0 ? new Vector3(p.x, p.y, p.z - half) : new Vector3(-p.x, p.y, half - p.z);
        }

        void DrawFighter(Fighter f, View v, int i)
        {
            bool down = f.State != FighterState.Boxing;
            float dt = Time.deltaTime * Fight.TimeScale;
            if (down && !v.Down)
            {
                // the way the punch that did it pushed, across the screen: falling straight back, away from the camera behind
                // the person, it read from there as still standing
                var way = f.FallWay;
                v.FallSide = Mathf.Abs(way.x) > 0.3f ? Mathf.Sign(way.x) * (i == 0 ? 1f : -1f) : i == 0 ? -1f : 1f;
                v.FallWay = new Vector3(v.FallSide * 0.12f, 0f, i == 0 ? -0.1f : 0.1f) * f.FallForce;
                v.Fallen = 0f;
            }
            v.Down = down;
            // down: the whole boxer falls onto its side, a little back (a pivot at its feet), thrown further the more rocked it was
            v.Fallen = Mathf.Lerp(v.Fallen, down ? 1f : 0f, 1f - Mathf.Exp(-dt * (down ? 6f : 5f)));
            var target = down ? Quaternion.Euler(i == 0 ? -15f : 15f, 0f, -v.FallSide * 82f) : Quaternion.identity;
            v.Root.position = World(i, Vector3.zero) + v.FallWay * v.Fallen;
            v.Root.rotation = Quaternion.Slerp(v.Root.rotation, target, 1f - Mathf.Exp(-dt * (down ? 6f : 5f)));
            v.Head.localPosition = Local(i, f.Head);
            // the body: wider than deep, so its turn into a punch shows
            Stretch(v.Torso, Local(i, f.TorsoLow), Local(i, f.TorsoHigh + new Vector3(0f, 0.06f, 0f)), RingRules.TorsoRadius * 2f, capsule: true);
            v.Torso.localRotation *= Quaternion.Euler(0f, -f.Turn, 0f);
            var fat = v.Torso.localScale;
            v.Torso.localScale = new Vector3(fat.x * 1.35f, fat.y, fat.z * 0.95f);
            v.Left.localPosition = Local(i, f.Left.Position);
            v.Right.localPosition = Local(i, f.Right.Position);
            var hips = Local(i, f.TorsoLow);
            foreach (int side in Sides)
            {
                var foot = Local(i, new Vector3(side * 0.12f, 0.05f, side * -0.05f));
                var hip = hips + Local(i, new Vector3(side * 0.08f, -0.06f, 0f));
                Stretch(side < 0 ? v.LeftLeg : v.RightLeg, foot, hip, 0.14f, capsule: true);
            }
        }

        /// <summary>A point of a fighter's frame in its view's root (which stands at its feet, facing the other).</summary>
        static Vector3 Local(int i, Vector3 p) => i == 0 ? p : new Vector3(-p.x, p.y, -p.z);

        /// <summary>Places a primitive between two points (a cylinder or capsule along them).</summary>
        static void Stretch(Transform t, Vector3 a, Vector3 b, float width, bool capsule = false)
        {
            var d = b - a;
            float len = Mathf.Max(1e-3f, d.magnitude);
            t.localPosition = (a + b) * 0.5f;
            t.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
            // Unity's cylinder is 2 tall at scale 1, its capsule 2 tall including its caps
            float height = capsule ? (len + width) / 2f : len / 2f;
            t.localScale = new Vector3(width, height, width);
        }

        // ---- the debug HUD

        GUIStyle _text, _big;

        void OnGUI()
        {
            if (Fight == null) return;
            if (_text == null)
            {
                _text = new GUIStyle(GUI.skin.label) { fontSize = 20, richText = true };
                _text.normal.textColor = Color.white;
                _big = new GUIStyle(_text) { fontSize = 64, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            }
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s;

            var me = Fight.Fighters[0];
            var cpu = Fight.Fighters[1];
            float tall = _details ? 150f : 116f;
            Gauges(new Rect(40, 30, 560, tall), T("Ti", "You"), me, false);
            Gauges(new Rect(w - 600, 30, 560, tall), RingRoster.Opponents[Opponent].Name + $"  ({Opponent + 1}/{RingRoster.Opponents.Length})", cpu, true);

            int left = Mathf.Max(0, Mathf.CeilToInt(RingRules.RoundSeconds - Fight.RoundClock));
            string clock = Fight.Phase == FightPhase.Over
                ? (Fight.End == FightEnd.KnockOut ? "K.O." : Fight.End == FightEnd.Draw ? T("Barazim", "Draw") : T("Vendim", "Decision"))
                : $"{T("Raundi", "Round")} {Fight.Round}   {left / 60}:{left % 60:00}";
            Label(new Rect(w / 2 - 250, 30, 500, 40), $"<b>{clock}</b>", TextAnchor.MiddleCenter);
            if (Fight.Phase == FightPhase.Count) Label(new Rect(w / 2 - 250, 70, 500, 40), $"{T("Numërimi", "Count")} {Fight.Count}", TextAnchor.MiddleCenter);

            if (Waiting) GUI.Label(new Rect(0, 130, w, 110), CommonStrings.ComeBack, _big);
            else if (_banner > 0f) GUI.Label(new Rect(0, 130, w, 110), _bannerText, _big);
            if (Fight.Phase == FightPhase.Over)
                Label(new Rect(0, 500, w, 40), T("OK / Space: lufta tjetër", "OK / Space: next bout"), TextAnchor.MiddleCenter);

            if (!_details) return;
            // what the person's side reads
            var i = me.Input;
            string Glove(Glove g) =>
                $"{(me.Input.Held(g.Side).y >= RingRules.FreeFaceFrom ? T("fytyra", "face") : T("trupi", "body"))}   {g.State}" +
                $"{(me.StunLeft > 0f ? " (hit)" : "")}   {(g.Strength > 0f ? $"{g.Kind} {g.Strength:0.0}" : "")}";
            Label(new Rect(40, 820, 900, 230),
                $"<b>{T("Hyrja", "Input")}: {InputSource}</b>{(Autoplay ? "  (P)" : "")}\n" +
                $"lean {me.Lean:+0.00;-0.00} m   down {me.Down:0.00} m   turn {me.Turn:0}" +
                $"   combo {me.Combo} ({me.ComboShare(-me.ComboHand):0.0})\n" +
                $"L held ({i.LeftHeld.x:+0.00;-0.00}, {i.LeftHeld.y:+0.00;-0.00})  {Glove(me.Left)}\n" +
                $"R held ({i.RightHeld.x:+0.00;-0.00}, {i.RightHeld.y:+0.00;-0.00})  {Glove(me.Right)}\n" +
                $"{T("kamera", "camera")}: {CameraPunches} {T("grushta", "punches")}   cpu: {_cpu.Mode}, {_cpu.Shape}",
                TextAnchor.UpperLeft);
            Label(new Rect(w - 760, 700, 720, 360), string.Join("\n", _log), TextAnchor.UpperLeft, 15);
            Label(new Rect(40, 1050, w - 80, 26),
                T("Taste: ← → anoju · ↓ ulu · C dorezat te gjoksi · B dorezat poshtë · G mbro barkun · F / R e majta (goditje / e madhe) · J / U e djathta · Shift e lehtë · 1-6 kundërshtari · P vetë",
                  "Keys: ← → lean · ↓ duck · C gloves at the chest · B gloves low · G body guard · F / R left (jolt / big jolt) · J / U right · Shift light · 1-6 opponent · P autoplay"),
                TextAnchor.UpperLeft, 15);
        }

        void Gauges(Rect r, string name, Fighter f, bool right)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            Label(new Rect(r.x + 14, r.y + 6, r.width - 28, 30), $"<b>{name}</b>   {T("rrëzime", "downs")} {f.Knockdowns}",
                right ? TextAnchor.UpperRight : TextAnchor.UpperLeft);
            Bar(new Rect(r.x + 14, r.y + 46, r.width - 28, 34), f.Health, f.MaxHealth, new Color(0.3f, 0.85f, 0.4f), right);
            Bar(new Rect(r.x + 14, r.y + 92, r.width - 28, 14), f.Stagger, 1f, new Color(1f, 0.75f, 0.2f), right);
            if (_details) Label(new Rect(r.x + 14, r.y + 110, r.width - 28, 30),
                $"{T("goditje", "landed")} {f.Landed}/{f.Thrown}   {T("blloqe", "blocks")} {f.Blocks}", right ? TextAnchor.UpperRight : TextAnchor.UpperLeft, 16);
        }

        static void Bar(Rect r, float value, float max, Color color, bool fromRight)
        {
            GUI.color = new Color(1f, 1f, 1f, 0.15f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            float wMax = r.width * Mathf.Clamp01(max);
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(fromRight ? new Rect(r.x, r.y, r.width - wMax, r.height) : new Rect(r.x + wMax, r.y, r.width - wMax, r.height), Texture2D.whiteTexture);
            float fill = r.width * Mathf.Clamp01(value);
            GUI.color = color;
            GUI.DrawTexture(fromRight ? new Rect(r.xMax - fill, r.y, fill, r.height) : new Rect(r.x, r.y, fill, r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void Label(Rect r, string text, TextAnchor anchor, int size = 20)
        {
            _text.alignment = anchor;
            _text.fontSize = size;
            GUI.Label(r, text, _text);
        }
    }
}
