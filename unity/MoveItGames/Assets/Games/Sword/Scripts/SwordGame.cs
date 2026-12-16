using System;
using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// "Shpata!" (2026-10-09; the overhaul of 2026-11-24, the user: "a complete polish of the sword game, graphics animation
    /// music effects models, ready for production for a console ... more like the box game ... also needs multiplayer").
    /// A young knight climbs from the village jetty to the Dragon Knight's ruins above the clouds (<see cref="SwordCampaign"/>:
    /// four places, three opponents each), duelling the way Wii Sports Resort's Swordplay does, with Superboks!'s shape:
    /// <list type="bullet">
    /// <item><b>The view</b> is Superboks!'s: behind the hero and a little above, the hero see-through
    /// (Tundu/AthleteGhost) with its sword and shield solid, the opponent in front (<see cref="FighterView"/>), the place round
    /// the platform (<see cref="SwordWorld"/>). Designed shots for the rest: the place and the opponent close up for the
    /// intro, the tumble into the water from the side in slow motion, the super's golden cut, the winner from the front.</item>
    /// <item><b>The duel</b> is <see cref="Duel"/>: no health, a platform over the water: every cut that lands pushes the
    /// other back, off the end = the round (first to two). The shield up stops chops, in front stops slashes and thrusts;
    /// a lean dodges (the attacker stumbles: counter!), a jump clears a sweep, two hands break a cover; power cuts go
    /// through shields; blades that meet clang; a full power bar and both arms up = the super. Out of time, the platform's
    /// ends crumble away.</item>
    /// <item><b>Two players</b>: <b>against each other</b> (the screen split, each over their own knight's shoulder, at a
    /// place of their choice) or <b>together</b> (one knight, both of them: either's cut swings it, either's shield guards
    /// it) against the climb.</item>
    /// <item><b>The map</b> (the waiting screen): players, the duel, the difficulty, the outfit, the sword; both hands up
    /// or OK to duel.</item>
    /// </list>
    /// Keys without a camera: J L slash, K chop, I two hands, ↑ ↓ the shield up or in front, ← → lean, space jump, D duck,
    /// S the super; the remote's OK slashes, its arrows hold the shield and the lean for a moment.
    /// </summary>
    public sealed partial class SwordGame : MonoBehaviour
    {
        /// <summary>The map, the duel's intro, the duel, its results; Showdown (its intro, waves, boss and results inside:
        /// SwordGame.Showdown.cs) and Speed Slice (its session's files) after Wii Sports Resort's (2026-12-08).</summary>
        public enum Phase { Waiting, Intro, Duel, Result, Showdown, Slice }
        enum Row { Game, Players, Duel, Difficulty, Outfit, Sword }

        [Header("Scene")]
        [SerializeField] Camera cam;
        [SerializeField] Light sun;
        [SerializeField] SwordWorld world;
        [SerializeField] SwordArt art = new SwordArt();
        [SerializeField, Tooltip("Tundu/Fx with the star texture: hit stars, confetti.")] Material sparkMaterial;
        [SerializeField, Tooltip("Tundu/Fx with the soft dot: sparks, spray, drops.")] Material dotMaterial;
        [SerializeField, Tooltip("Tundu/Portrait: a round portrait in the HUD.")] Material portraitMaterial;
        [SerializeField] float introSeconds = 3.8f, resultDelay = 2.4f;

        const string ProgressKey = "sword.progress";
        /// <summary>The hero a little smaller than the climb's opponents: they get bigger (and stronger) up the climb.</summary>
        public const float HeroSize = 0.9f;

        public Phase Current { get; private set; }
        public Duel Duel => _duel;
        public SwordProgress Progress => _progress;
        public SwordDifficulty Difficulty => (SwordDifficulty)_progress.Difficulty;
        public int SelectedDuel => _progress.Selected[_progress.Difficulty];
        /// <summary>The players of the duel on (or the menu's, waiting): 0 one, 1 against each other, 2 together.</summary>
        public int Mode
        {
            get
            {
                if (Current != Phase.Waiting) return _mode;
                int m = _progress.Game == 0 ? _progress.Players : 0;
                if (_progress.Game == 1) SliceMapMode(ref m);
                return m;
            }
        }
        public DuelReward LastReward { get; private set; }
        public FighterView Hero => _views[0];
        public FighterView Foe => _views[1];
        /// <summary>Player <paramref name="player"/>'s moves reader (tests and logs: what the camera's samples were read as).</summary>
        public DuelMoves MovesOf(int player) => _players[player].Moves;
        /// <summary>Every event of the duel (tests and logs).</summary>
        public event Action<DuelEvent> DuelEvents;
        /// <summary>Tests: nothing is saved.</summary>
        public static bool Saving = true;

        BodyInput _input;
        MotionDebugOverlay _mirror;
        bool _mirrorWasVisible;
        SwordProgress _progress;
        Duel _duel;
        int _mode;
        readonly FighterView[] _views = new FighterView[2];
        string _foeId, _heroLook;
        SwordFx _fx;
        SwordPortraits _portraits;
        double _lastSample;
        float _phaseTime, _shake, _slowMo = 1f, _slowUntil, _kick;
        bool _paused, _ghost;
        Row _row = Row.Duel;
        readonly System.Random _rng = new System.Random(20261124);

        // the players: their bodies, their moves, what the camera last showed
        sealed class Player
        {
            public readonly DuelMoves Moves = new DuelMoves();
            public readonly List<SwordCut> Cuts = new List<SwordCut>();
            public Body Body;
            public double LastSample;
            public double Settled = double.NegativeInfinity;
        }

        readonly Player[] _players = { new Player(), new Player() };
        readonly PlayerSlots _slots = new PlayerSlots { Area = TwoArea };
        float _readySince = -1f;
        const float JoinWait = 4f, GoneAfter = 0.6f;

        // keys and the remote: what they hold
        float _keyHighUntil, _keyFrontUntil, _keyLeanUntil, _keyDuckUntil, _keyJumpUntil;
        int _keyLean, _nextFrom = 1;

        // calls in the middle, popups at the fighters
        readonly List<(string text, string sub, Color colour, float at, float life, int size, bool swords, bool gold, Color tint)> _calls =
            new List<(string, string, Color, float, float, int, bool, bool, Color)>();
        readonly List<Popup> _popups = new List<Popup>();
        float _tipUntil, _hurtFlash, _dodgeFlash, _superFlash;
        string _tip;
        int _blockedInRow;
        bool _coverTipShown, _teeterShown;

        sealed class Popup { public Vector3 World; public string Text; public Color Color; public float Age; public Camera Cam; }

        static readonly PlayArea Area = new PlayArea(BodyPart.Hips, side: 0.5f, above: 0.4f);
        static readonly PlayArea TwoArea = new PlayArea(BodyPart.Hips, side: 0.4f, above: 0.4f);
        static readonly Color Sun = new Color(1f, 0.79f, 0.24f), Coral = new Color(1f, 0.35f, 0.31f), Sky = new Color(0.19f, 0.78f, 0.96f),
                              Grape = new Color(0.48f, 0.38f, 1f), Leaf = new Color(0.44f, 0.84f, 0.42f);

        // ------------------------------------------------------------------ lifecycle

        void Start()
        {
            useGUILayout = false;
            _input = BodyInput.Instance != null ? BodyInput.Instance : FindAnyObjectByType<BodyInput>();
            PlayerGate.Use(_input, Area);
            _mirror = MotionSystem.Instance != null ? MotionSystem.Instance.GetComponent<MotionDebugOverlay>() : null;
            if (_mirror != null) _mirrorWasVisible = _mirror.Visible;
            _progress = SwordProgress.Load(PlayerPrefs.GetString(ProgressKey, ""));
            // measuring on the box (PerfLab): autoplay=1 = the hero duels by itself, stage=<0-3> = that place's champion again
            // and again, mode=versus|together; nothing saved
            Autoplay |= PerfSwitches.Get("autoplay") == "1";
            _perfStage = PerfSwitches.Get("stage");
            if (int.TryParse(_perfStage, out int stage)) MeasureStage(stage);
            string mode = PerfSwitches.Get("mode");
            if (mode == "versus" || mode == "together") { _progress.Players = mode == "versus" ? 1 : 2; _measuring = true; }
            _measuring |= Autoplay;
            ShowdownStart();
            SliceStart();
            world.Init(art, sun, cam);
            // every material compiled now, behind the scene's load, not at its first use mid-game (SwordWorld.Prewarm)
            SwordWorld.Prewarm(new[]
            {
                art.place, art.placeLite, art.placeSky, art.placeWater, art.placePlanks, art.halo, art.glow, art.crowd, art.athlete,
                art.ghostDepth, art.ghostColour, art.cape, art.burst, sparkMaterial, dotMaterial, portraitMaterial,
            });
            _fx = SwordFx.Create(sparkMaterial, dotMaterial, art.glow, art.burst, art.sheetJson, cam);
            _portraits = new SwordPortraits();
            if (cam != null) cam.nearClipPlane = 0.08f;
            ShowDuel(true);
            SetPhase(Phase.Waiting);
            GameAudio.PlayMusic("sword_map");
        }

        void OnDestroy()
        {
            if (_mirror != null) _mirror.Visible = _mirrorWasVisible;
            Time.timeScale = 1f;
            _hudBatch?.Dispose();
            _portraits?.Dispose();
            if (_ghostDepth != null) { Destroy(_ghostDepth); Destroy(_ghostColour); Destroy(_kitStencil); }
            if (_split) BoxGraphics.SetSplit(false);
            AndroidMotionService.SetFocus(0);
        }

        void Save()
        {
            if (!Saving || _measuring) return;
            PlayerPrefs.SetString(ProgressKey, _progress.Save());
            PlayerPrefs.Save();
        }

        void SetPhase(Phase phase)
        {
            Current = phase;
            _phaseTime = 0f;
            if (_mirror != null) _mirror.Visible = phase == Phase.Waiting && _mirrorWasVisible;
            if (phase is Phase.Waiting or Phase.Result) _slots.ClearReady();
            ApplyViewports();
        }

        bool TwoPlayers => Mode != 0;
        bool UsingKeys => !TwoPlayers && (_input == null || _input.UsingKeyboard || PlayerGate.State(_input) == GateState.NoService);
        bool StartPressed() => (_input != null && PlayerGate.StartPressed(_input)) || RemoteInput.Confirm;

        // ------------------------------------------------------------------ the fighters on the platform

        /// <summary>The place the menu's duel is at.</summary>
        int PlaceNow => Mode == 1 ? Mathf.Clamp(_progress.VersusStage, 0, SwordCampaign.Stages.Length - 1) : MapFoe.Stage;

        /// <summary>The opponent the map shows: the chosen duel's, or the chosen Showdown stage's boss.</summary>
        OpponentProfile MapFoe
        {
            get
            {
                if (_progress.Game == 2 && Current is Phase.Waiting or Phase.Showdown) return ShowdownBossNow;
                var foe = SwordCampaign.Opponent(SelectedDuel);
                if (_progress.Game == 1 && Current is Phase.Waiting or Phase.Slice) SliceMapFoe(ref foe);
                return foe;
            }
        }

        /// <summary>The place of the duel chosen, the hero (or player 1) and the opponent (or player 2) standing on it.</summary>
        void ShowDuel(bool rebuildHero)
        {
            world.Build(PlaceNow);
            bool versus = Mode == 1;
            int swordHand = _players[0].Moves.RightHanded ? 1 : 0;
            string heroLook = $"{_progress.Outfit}/{_progress.Sword}/{swordHand}";
            if (_views[0] == null || rebuildHero || heroLook != _heroLook)
            {
                if (_views[0] != null) Destroy(_views[0].gameObject);
                var sword = SwordLooks.HeroSword(_progress.Sword);
                var shield = SwordLooks.HeroShield(_progress.Outfit);
                _views[0] = FighterView.Create("Hero", world.transform, SwordLooks.Hero(_progress.Outfit), HeroSize, true, swordHand,
                                               art.KitMesh(sword.Mesh), sword.Colours, art.KitMesh(shield.Mesh), shield.Colours, art.athlete,
                                               SwordLooks.Cape(_progress.Outfit), art.cape);
                _views[0].transform.localPosition = new Vector3(0f, SwordWorld.PlatformY, -0.9f);
                _ghost = false;
                _heroLook = heroLook;
                _portraits.Forget(0);
            }
            string foeId = versus ? "#player2" : MapFoe.Id;
            if (_views[1] == null || _foeId != foeId)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                if (_views[1] != null) Destroy(_views[1].gameObject);
                if (versus)
                {
                    var sword = SwordLooks.HeroSword(0);
                    var shield = SwordLooks.HeroShield(0, player2: true);
                    _views[1] = FighterView.Create("Player 2", world.transform, SwordLooks.Player2(), HeroSize, true,
                                                   _players[1].Moves.RightHanded ? 1 : 0, art.KitMesh(sword.Mesh), sword.Colours,
                                                   art.KitMesh(shield.Mesh), shield.Colours, art.athlete, SwordLooks.Player2Cape, art.cape);
                }
                else
                {
                    var o = MapFoe;
                    var look = SwordLooks.Opponent(o.Id);
                    _views[1] = FighterView.Create(o.Name, world.transform, look.Look, o.Scale, false, 1, art.KitMesh(look.Sword.Mesh), look.Sword.Colours,
                                                   look.Shield.None ? null : art.KitMesh(look.Shield.Mesh), look.Shield.Colours, art.athlete, look.Cape, art.cape);
                }
                _views[1].transform.localPosition = new Vector3(0f, SwordWorld.PlatformY, 0.9f);
                _views[1].transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                _foeId = foeId;
                Debug.Log($"[Sword] {foeId} built in {watch.ElapsedMilliseconds} ms");
                _portraits.Forget(1);
            }
        }

        /// <summary>The hero see-through (from behind, in the duel) or solid (the shots from the front, the map).</summary>
        void Ghost(bool on)
        {
            var hero = _views[0];
            if (hero == null || on == _ghost) return;
            _ghost = on;
            MakeGhostMaterials();
            hero.SeeThrough(on ? _ghostDepth : null, on ? _ghostColour : null, art.cape, _kitStencil);
            if (!on && hero.Chibi != null) hero.Chibi.Low = false;
        }

        // the see-through hero's materials: copies of the scene's (the stencil and the head set at runtime, never into the
        // assets): its hair one glassy volume round its head, its sword and shield left solid (the console polish)
        Material _ghostDepth, _ghostColour, _kitStencil;
        const int KitStencil = 2;

        void MakeGhostMaterials()
        {
            if (_ghostDepth != null || art.ghostDepth == null || art.ghostColour == null || art.athlete == null) return;
            _ghostDepth = new Material(art.ghostDepth) { name = "Ghost depth (Shpata!)" };
            _ghostColour = new Material(art.ghostColour) { name = "Ghost colour (Shpata!)" };
            foreach (var m in new[] { _ghostDepth, _ghostColour })
            {
                m.SetFloat("_StencilRef", KitStencil);
                m.SetFloat("_StencilComp", (float)UnityEngine.Rendering.CompareFunction.NotEqual);
            }
            _ghostColour.SetFloat("_Alpha", 0.24f);
            _kitStencil = new Material(art.athlete) { name = "Kit marking the stencil (Shpata!)" };
            _kitStencil.SetFloat("_StencilRef", KitStencil);
            _kitStencil.SetFloat("_StencilPass", (float)UnityEngine.Rendering.StencilOp.Replace);
        }

        /// <summary>The see-through hero's head for its hair's glow (each frame while it's see-through).</summary>
        void GhostHead()
        {
            if (!_ghost || _ghostDepth == null || _views[0] == null || _views[0].Chibi == null) return;
            var h = _views[0].Chibi.HeadPosition;
            var v = new Vector4(h.x, h.y, h.z, 1f);
            _ghostDepth.SetVector("_GhostHead", v);
            _ghostColour.SetVector("_GhostHead", v);
        }

        // ------------------------------------------------------------------ the frame

        void Update()
        {
            if (GameNavigation.HandleCommonKeys()) return;
            FollowPerfStage();
            float dt = Time.deltaTime;
            _phaseTime += dt;
            var tracker = MotionSystem.Instance != null ? MotionSystem.Instance.Tracker : null;
            _slots.Locked = Current is Phase.Intro or Phase.Duel or Phase.Slice && _mode != 0;
            if (tracker != null) _slots.Update(tracker.Bodies);
            AskForPeople();
            ReadBodies();
            switch (Current)
            {
                case Phase.Waiting:
                    Menu();
                    if (_progress.Game != 0)
                    {
                        // the solo games: both hands up or OK (the game playing itself: at once)
                        // (Speed Slice may be two players side by side: both ready)
                        bool sliceAlone = false;
                        if (_phaseTime > 0.6f && (Autoplay && _phaseTime > 2f || ReadyToGo(_progress.Game == 1 ? Mode : 0, out sliceAlone)))
                        {
                            if (_progress.Game == 2) BeginShowdown();
                            else SliceBegin(sliceAlone);
                        }
                    }
                    else if (_phaseTime > 0.6f && _progress.Unlocked(Difficulty, SelectedDuel) || _phaseTime > 0.6f && Mode == 1)
                    {
                        if (Autoplay && _phaseTime > 2f) BeginIntro(Mode);
                        else if (ReadyToGo(Mode, out bool alone)) BeginIntro(alone ? 0 : Mode);
                    }
                    IdleViews(dt);
                    break;
                case Phase.Intro:
                    IdleViews(dt);
                    if (_phaseTime >= 1.45f && _phaseTime - dt < 1.45f && _views[1] != null) _views[1].Salute(1.3f);
                    if (_phaseTime >= 2.75f && _phaseTime - dt < 2.75f && _views[0] != null) _views[0].Salute(0.9f);
                    if (_phaseTime >= introSeconds) BeginDuel();
                    break;
                case Phase.Duel:
                    DuelFrame(dt);
                    break;
                case Phase.Showdown:
                    ShowdownFrame(dt);
                    break;
                case Phase.Slice:
                    SliceFrame(dt);
                    break;
                case Phase.Result:
                    ResultViews(dt);
                    if (_phaseTime > resultDelay)
                    {
                        if (ReadyToGo(_mode, out bool alone) || Autoplay && _phaseTime > resultDelay + 1.5f)
                        {
                            // won: the next duel (the map moved on); lost: the same again (measuring: the place's champion)
                            if (_autoDuel >= 0) _progress.Selected[_progress.Difficulty] = _autoDuel;
                            if (alone) _progress.Players = 0;
                            ShowDuel(LastReward != null && (LastReward.NewOutfits.Count > 0 || LastReward.NewSword >= 0));
                            BeginIntro(alone ? 0 : _mode);
                        }
                        else if (RemoteInput.Left || RemoteInput.Right || RemoteInput.Up || RemoteInput.Down)
                        {
                            ShowDuel(false);
                            SetPhase(Phase.Waiting);
                            GameAudio.PlayMusic("sword_map");
                        }
                    }
                    break;
            }
            _fx.Air(world.Place, dt);
            UpdatePopups(dt);
            UpdateFocus();
        }

        void LateUpdate()
        {
            UpdateCamera(Time.deltaTime);
            GhostHead();
            DrawGlows();
            if (_views[0] != null && _views[1] != null)
            {
                _portraits.Ensure(0, _views[0]);
                _portraits.Ensure(1, _views[1]);
            }
        }

        /// <summary>
        /// The box's pose AI: two people while two play or a two-player game is chosen, else one (the player keeps the AI's
        /// full rate even with someone else in view).
        /// </summary>
        void AskForPeople()
        {
            if (!TwoPlayers)
            {
                var body = MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null;
                AndroidMotionService.SetPeople(1, keep: body != null ? body.ServiceTrack : 0);
            }
            else AndroidMotionService.SetPeople(2, BoxGraphics.Current.TwoPlayerRuns);
        }

        /// <summary>Two players share the box's pose AI (each ~15 looks a second): in a duel both may cut at any moment, so
        /// the share stays even, except while the opponent winds up against the two of them together: then the one whose
        /// half is attacked... (both guard one knight: even). The focus stays off: kept for symmetry with Tenis!.</summary>
        void UpdateFocus() => AndroidMotionService.SetFocus(0);

        /// <summary>
        /// Whether the players are ready: one player raises their hands (or Enter / OK); two both raise theirs (or OK with
        /// both in place). One of two who raised their hands with nobody else in view plays alone after
        /// <see cref="JoinWait"/> s (<paramref name="alone"/>).
        /// </summary>
        bool ReadyToGo(int mode, out bool alone)
        {
            alone = false;
            if (mode == 0)
            {
                _readySince = -1f;
                _slots.ClearReady();
                return StartPressed();
            }
            if (PlayerGate.State(_input) == GateState.NoService) return false;
            if ((_slots[0].Ready && _slots[1].Ready) || (RemoteInput.Confirm && _slots.BothCanPlay)) return true;
            int ready = _slots[0].Ready ? 0 : _slots[1].Ready ? 1 : -1;
            if (ready < 0 || _slots.Present >= 2)
            {
                _readySince = -1f;
                return false;
            }
            if (_readySince < 0f) _readySince = Time.time;
            if (Time.time - _readySince < JoinWait) return false;
            MotionSystem.Instance?.Tracker.SetActive(_slots[ready].Body);
            alone = true;
            return true;
        }

        /// <summary>The map's rows (the remote): ↑ ↓ pick one, ← → change it.</summary>
        void Menu()
        {
            if (RemoteInput.Up || RemoteInput.Down)
            {
                var rows = Rows();
                int i = Mathf.Max(0, rows.IndexOf(_row));
                _row = rows[(i + (RemoteInput.Down ? 1 : rows.Count - 1)) % rows.Count];
                GameAudio.Sfx("ui_move", 0.5f);
                return;
            }
            int step = RemoteInput.Right ? 1 : RemoteInput.Left ? -1 : 0;
            if (step == 0) return;
            if (_progress.Game == 1)
            {
                bool handled = false;
                SliceMenu(_row, step, ref handled);
                if (handled) return;
            }
            switch (_row)
            {
                case Row.Game:
                    _progress.Game = (_progress.Game + step + SwordProgress.Games) % SwordProgress.Games;
                    _readySince = -1f;
                    _slots.ClearReady();
                    if (!Rows().Contains(_row)) _row = Row.Game;
                    ShowDuel(false);
                    break;
                case Row.Duel when _progress.Game == 2:
                    if (!ShowdownStep(step)) { GameAudio.Sfx("ui_back", 0.5f); return; }
                    ShowDuel(false);
                    break;
                case Row.Players:
                    _progress.Players = (_progress.Players + step + 3) % 3;
                    _readySince = -1f;
                    _slots.ClearReady();
                    ShowDuel(false);
                    break;
                case Row.Duel when Mode == 1:
                {
                    // two against each other: the place (any opened at any difficulty)
                    int s = _progress.VersusStage;
                    for (int k = 0; k < SwordCampaign.Stages.Length; k++)
                    {
                        s = (s + step + SwordCampaign.Stages.Length) % SwordCampaign.Stages.Length;
                        if (_progress.StageOpen(s)) break;
                    }
                    _progress.VersusStage = s;
                    ShowDuel(false);
                    break;
                }
                case Row.Duel:
                {
                    int next = Mathf.Clamp(SelectedDuel + step, 0, SwordCampaign.Fights - 1);
                    if (!_progress.Unlocked(Difficulty, next)) { GameAudio.Sfx("ui_back", 0.5f); return; }
                    _progress.Selected[_progress.Difficulty] = next;
                    ShowDuel(false);
                    break;
                }
                case Row.Difficulty:
                    _progress.Difficulty = Mathf.Clamp(_progress.Difficulty + step, 0, SwordProgress.Difficulties - 1);
                    ShowDuel(false);
                    break;
                case Row.Outfit:
                {
                    int n = _progress.OutfitsUnlocked;
                    _progress.Outfit = (_progress.Outfit + step + n) % n;
                    ShowDuel(true);
                    break;
                }
                default:
                {
                    int s = _progress.Sword;
                    for (int k = 0; k < SwordProgress.SwordCount; k++)
                    {
                        s = (s + step + SwordProgress.SwordCount) % SwordProgress.SwordCount;
                        if (_progress.SwordUnlocked(s)) break;
                    }
                    _progress.Sword = s;
                    ShowDuel(true);
                    break;
                }
            }
            GameAudio.Sfx("ui_select", 0.5f);
            Save();
        }

        /// <summary>The map's rows for the players chosen (against each other: the place instead of the duel, no outfit or
        /// sword: player 2 has neither).</summary>
        List<Row> Rows()
        {
            var rows = new List<Row> { Row.Game };
            if (_progress.Game == 1) SliceRows(rows);
            // the solo games (Speed Slice, Showdown) have no players' row; Speed Slice no duel's
            if (_progress.Game == 0) rows.Add(Row.Players);
            if (_progress.Game != 1) rows.Add(Row.Duel);
            rows.Add(Row.Difficulty);
            if (Mode != 1) { rows.Add(Row.Outfit); rows.Add(Row.Sword); }
            return rows;
        }

        /// <summary>Test hook: picks the players, a duel and a difficulty (as if chosen on the map).</summary>
        public void Choose(SwordDifficulty difficulty, int duel, int players = 0)
        {
            _progress.Difficulty = (int)difficulty;
            _progress.Selected[(int)difficulty] = duel;
            _progress.Players = players;
            ShowDuel(false);
        }

        /// <summary>Test hook: every duel open at <paramref name="difficulty"/>.</summary>
        public void OpenAll(SwordDifficulty difficulty)
        {
            for (int i = 0; i < SwordCampaign.Fights - 1; i++)
                if (!_progress.Won(difficulty, i)) _progress.SetStars(difficulty, i, 1);
        }

        /// <summary>Test hook and the map's start: the intro, then the duel.</summary>
        public void BeginIntro(int mode)
        {
            _progress.Players = mode;
            _mode = mode;
            ShowDuel(false);
            _duel = null;
            _calls.Clear();
            world.ResetPlanks();
            SetPhase(Phase.Intro);
            GameAudio.PlayMusic(DuelSong(PlaceNow));
            GameAudio.Sfx("ready", 0.7f);
            world.CheerCrowd(0.6f);
        }

        /// <summary>Each place's arrangement of the duel's tune (tools/music/sword_songs.py; the console polish of
        /// 2026-11-25): the lake's swashbuckler, the cove's hornpipe, the castle's night march, the finale above the
        /// clouds.</summary>
        static string DuelSong(int place) => place switch { 1 => "sword_ship", 2 => "sword_castle", 3 => "sword_clouds", _ => "sword" };

        void BeginDuel()
        {
            var level = _mode == 1 ? SwordLevel.ForVersus(Difficulty) : SwordLevel.For(Difficulty, SelectedDuel, together: _mode == 2);
            _duel = new Duel(level, Environment.TickCount);
            foreach (var p in _players) p.Moves.Recenter();
            _slots.Recenter();
            _blockedInRow = 0;
            _coverTipShown = _teeterShown = _feintTipShown = false;
            _tickSecs = -1;
            _slowMo = 1f;
            _overAt = -1f;
            _splashed = false;
            SetPhase(Phase.Duel);
            if (_input != null && PlayerGate.State(_input) != GateState.NoService) _input.PreferBody();
            Debug.Log($"[Sword] Duel {SelectedDuel} ({(_mode == 1 ? "versus" : SwordCampaign.Opponent(SelectedDuel).Id)}) at {Difficulty}, " +
                      $"players {_mode}, strength {level.Strength:0.00}");
        }

        void DuelFrame(float dt)
        {
            _paused = !Autoplay && (_mode == 0 ? !UsingKeys && PlayerGate.ShouldPause(_input) : TwoPlayersPaused());
            if (_paused || _duel == null) return;
            if (Autoplay) ReadAutoplay();
            else if (UsingKeys) ReadKeys();
            else if (_mode == 2) TogetherPose();
            // a hit-stop freezes the duel for a few frames (the blow's weight), then Wii's slow motion on a dodge
            float step = dt * (Time.unscaledTime < _hitStopUntil ? 0.03f : Time.unscaledTime < _slowUntil ? _slowMo : 1f);
            _duel.Step(step);
            foreach (var e in _duel.Events) Handle(e);
            _duel.Events.Clear();
            Countdown();
            UpdateViews(step);
            if (_duel.Sudden) world.StepPlanks(_duel.EdgeHero, _duel.EdgeFoe, (float)_duel.Time);
            if (_duel.Phase == DuelPhase.Over && _overAt < 0f) _overAt = Time.time;
            if (_overAt > 0f && Time.time - _overAt > 4.2f) EndDuel();
        }

        float _overAt = -1f;
        bool _feintTipShown;
        int _tickSecs = -1;

        /// <summary>The round's last ten seconds tick (Wii's countdown: a knock each second, a brighter double knock for
        /// the last three; the HUD's clock pulses with it).</summary>
        void Countdown()
        {
            if (_duel.Phase != DuelPhase.Fighting || _duel.Sudden) return;
            int secs = Mathf.CeilToInt(_duel.RoundClock);
            if (secs == _tickSecs || secs > 10 || secs < 1) return;
            _tickSecs = secs;
            if (secs == 10) GameAudio.Sfx("sword_tick_hi", 0.6f, 0.8f);
            else if (secs <= 3) GameAudio.Sfx("sword_tick_hi", 0.65f);
            else GameAudio.Sfx("sword_tick", 0.55f);
        }

        /// <summary>Two players: the duel waits while one of them is out of view (unseen for <see cref="GoneAfter"/>) or
        /// hasn't stood still since coming back.</summary>
        bool TwoPlayersPaused()
        {
            for (int k = 0; k < 2; k++)
            {
                var s = _slots[k];
                if (!s.SeenWithin(GoneAfter) || !s.Calibrated) return true;
            }
            return false;
        }

        void EndDuel()
        {
            _overAt = -1f;
            bool heroWon = _duel.HeroWon;
            if (_mode != 1) LastReward = _progress.Record(Difficulty, SelectedDuel, heroWon, _duel.Stars);
            else LastReward = null;
            Save();
            SetPhase(Phase.Result);
            if (heroWon || _mode == 1)
            {
                GameAudio.Jingle("jingle_win", 0.3f);
                _fx.Confetti(new Vector3(0f, SwordWorld.PlatformY + 1f, _views[_duel.Winner].transform.position.z), LastReward != null && LastReward.Banner ? 240 : 120);
                world.CheerCrowd(1f);
            }
            else GameAudio.Jingle("jingle_gameover", 0.2f);
            var h = _duel.Hero;
            Debug.Log($"[Sword] Duel over: {(_mode == 1 ? $"player {_duel.Winner + 1} won" : heroWon ? "won" : "lost")} {h.Wins}-{_duel.Foe.Wins}, " +
                      $"{_duel.Stars} stars; cuts {h.Landed}/{h.Thrown}, blocks {h.Blocks}, dodges {h.Dodges}, clashes {h.Clashes}, " +
                      $"hits taken {h.HitsTaken}, falls {h.Falls}, supers {h.Supers}, counters {h.Counters}, covers broken {h.CoversBroken}");
        }

        /// <summary>Between duels: both fighters in their stance (the hero follows the player's shield even here: they can
        /// try the moves before the duel).</summary>
        void IdleViews(float dt)
        {
            for (int i = 0; i < 2; i++)
            {
                var v = _views[i];
                if (v == null) continue;
                v.transform.localPosition = new Vector3(0f, SwordWorld.PlatformY, i == 0 ? -0.9f : 0.9f * (i == 1 && Mode != 1 ? 1f + 0.12f * (MapFoe.Scale - 1f) : 1f));
                v.transform.localRotation = Quaternion.Euler(0f, i == 0 ? 0f : 180f, 0f);
                bool human = i == 0 || Mode == 1;
                var guard = human && !UsingKeys ? _players[PlayerOf(i)].Moves.Pose.Shield : Guard.Front;
                v.Idle(guard, dt);
            }
        }

        /// <summary>The results: the winner cheering on the platform, the other bobbing in the water.</summary>
        void ResultViews(float dt)
        {
            if (_duel == null) { IdleViews(dt); return; }
            UpdateViews(dt);
        }

        /// <summary>The fighter player <paramref name="player"/> drives (together: both the hero), and back.</summary>
        int FighterOf(int player) => _mode == 1 ? player : 0;
        int PlayerOf(int fighter) => Mode == 1 ? fighter : 0;

        // ------------------------------------------------------------------ the fighters each frame

        bool _splashed;
        readonly float[] _z = new float[2];

        void UpdateViews(float dt)
        {
            for (int i = 0; i < 2; i++)
            {
                var v = _views[i];
                if (v == null) continue;
                var f = _duel.Fighters[i];
                float target = _duel.PositionOf(i);
                _z[i] = Current == Phase.Duel && _duel.Phase == DuelPhase.Fighting ? Mathf.Lerp(_z[i], target, 1f - Mathf.Exp(-12f * dt)) : target;
                var pos = new Vector3(0f, SwordWorld.PlatformY, _z[i]);
                var rot = Quaternion.Euler(0f, i == 0 ? 0f : 180f, 0f);
                // between rounds both back at their marks (the one who fell climbed out); pushed off: a stumble back over the
                // edge, the tumble, the splash, bobbing in the water after
                if (_duel.Phase == DuelPhase.Rest)
                {
                    _z[i] = (i == 0 ? -0.5f : 0.5f) * _duel.Level.Gap;
                    pos.z = _z[i];
                }
                else if (_duel.Faller == i && _duel.Phase is DuelPhase.Falling or DuelPhase.Over || f.Act == Act.Out)
                    FallPose(i, ref pos, ref rot);
                v.transform.localPosition = pos;
                v.transform.localRotation = rot;
                if (f.Human) v.FollowHuman(_duel, i, LiveOf(i), dt);
                else v.FollowAi(_duel, i, dt);
            }
        }

        /// <summary>Where a fighter pushed off is (along the duel: its edge, then out over the water), and how it's turned.</summary>
        void FallPose(int i, ref Vector3 pos, ref Quaternion rot)
        {
            float t = _duel.Phase == DuelPhase.Falling ? _duel.PhaseTime : SwordLevel.FallSeconds;
            float away = i == 0 ? -1f : 1f;
            float edge = i == 0 ? _duel.EdgeHero : _duel.EdgeFoe;
            bool clouds = world.Place == 3;
            float waterY = clouds ? -4.2f : 0f;
            float z, y, tip;
            if (t < 0.35f)
            {
                float u = t / 0.35f;
                z = edge - away * 0.1f + away * 0.15f * u;
                y = SwordWorld.PlatformY;
                tip = 30f * u;
            }
            else
            {
                float ft = t - 0.35f;
                z = edge + away * (0.05f + Mathf.Min(1.1f, ft * 1.6f));
                y = SwordWorld.PlatformY - 0.5f * 9.81f * ft * ft;
                tip = 30f + Mathf.Min(70f, ft * 160f);
                float floor = clouds ? waterY : waterY - 0.72f;
                if (y < waterY + 0.05f && !_splashed && _duel.Phase == DuelPhase.Falling)
                {
                    _splashed = true;
                    var at = new Vector3(0f, waterY, z);
                    _fx.Splash(at, clouds);
                    if (!clouds) world.Splash(at);
                    GameAudio.Sfx(clouds ? "sword_poof" : "sword_splash", 1f);
                    _shake = Mathf.Max(_shake, 0.35f);
                }
                if (y <= floor)
                {
                    // in the water: upright, bobbing, its head out (above the clouds: sitting on one)
                    y = floor + 0.05f * Mathf.Sin(Time.time * 2.2f + i);
                    tip = 0f;
                }
            }
            pos = new Vector3(0f, y, z);
            // the tumble backward: round its own x axis, away from the platform
            rot = Quaternion.Euler(0f, i == 0 ? 0f : 180f, 0f) * Quaternion.Euler(-tip, 0f, 0f);
        }

        /// <summary>What player-driven fighter <paramref name="i"/> shows this frame (the camera's pose, the keys', the
        /// autoplay's; together: both players').</summary>
        FighterView.Live LiveOf(int i)
        {
            var live = new FighterView.Live();
            if (Autoplay && i == 0) return FromPose(_autoPose, 0f);
            if (UsingKeys && i == 0) return FromPose(_keyPose, 0f);
            if (_mode == 2 && i == 0)
            {
                var a = _players[0].Moves;
                var b = _players[1].Moves;
                live = FromPose(Merge(a.Pose, b.Pose), 0f);
                live.Lean = Mathf.Clamp(a.LeanAmount + b.LeanAmount, -1f, 1f);
                live.Duck = Mathf.Max(a.DuckAmount, b.DuckAmount);
                live.Jump = Mathf.Max(a.JumpAmount, b.JumpAmount);
                return live;
            }
            var m = _players[PlayerOf(i)].Moves;
            live = FromPose(m.Pose, 0f);
            live.Lean = m.LeanAmount;
            live.Duck = m.DuckAmount;
            live.Jump = m.JumpAmount;
            // the sword leans a little with the hand (mirrored screen: the player's right is the screen's right)
            live.SwordHand = new Vector2(Mathf.Clamp(m.SwordWrist.x, -1f, 1f), Mathf.Clamp(m.SwordWrist.y + 0.3f, -1f, 1f));
            return live;
        }

        static FighterView.Live FromPose(DuelPose p, float _) => new FighterView.Live
        {
            Shield = p.Shield, Lean = p.Lean, Duck = p.Duck ? 1f : 0f, Jump = p.Jump ? 1f : 0f, ArmsUp = p.ArmsUp,
        };

        /// <summary>Together: one knight, two players' bodies: the shield either of them holds (up over in front), the
        /// leans added, either's duck or jump, either's arms up.</summary>
        static DuelPose Merge(DuelPose a, DuelPose b) => new DuelPose
        {
            Shield = a.Shield == Guard.High || b.Shield == Guard.High ? Guard.High : a.Shield == Guard.Front || b.Shield == Guard.Front ? Guard.Front : Guard.Open,
            Lean = Math.Sign(a.Lean + b.Lean),
            Duck = a.Duck || b.Duck,
            Jump = a.Jump || b.Jump,
            ArmsUp = a.ArmsUp || b.ArmsUp,
            HeadX = Mathf.Abs(a.HeadX) > Mathf.Abs(b.HeadX) ? a.HeadX : b.HeadX,
            HeadDrop = Mathf.Max(a.HeadDrop, b.HeadDrop),
            Lift = Mathf.Max(a.Lift, b.Lift),
        };

        /// <summary>Together: the two players' poses as one knight's, up to where both cameras have told everything.</summary>
        void TogetherPose()
        {
            double a = _players[0].Settled, b = _players[1].Settled;
            if (double.IsNegativeInfinity(a) || double.IsNegativeInfinity(b)) return;
            double t = Math.Min(a, b);
            _duel.Pose(0, t, Merge(_players[0].Moves.Pose, _players[1].Moves.Pose));
            _duel.SawUntil(0, t);
        }

        // ------------------------------------------------------------------ input

        Body BodyOf(int player) => Mode == 0
            ? (player == 0 && MotionSystem.Instance != null ? MotionSystem.Instance.ActiveBody : null)
            : _slots[player].Body;

        /// <summary>Every player's new camera samples.</summary>
        void ReadBodies()
        {
            int players = Mode == 0 ? 1 : 2;
            for (int k = 0; k < players; k++) ReadBody(k, BodyOf(k));
        }

        /// <summary>
        /// A new camera sample of player <paramref name="k"/>: the moves reader takes the joints (raw: it filters the pose
        /// model's glitches itself); its cuts go to the rules with the duel time the camera saw them (the sample's age taken
        /// off now), its pose too, then how far the camera has told everything.
        /// </summary>
        void ReadBody(int k, Body body)
        {
            var p = _players[k];
            if (body != p.Body)
            {
                p.Body = body;
                p.Moves.Reset();
                p.LastSample = 0;
                p.Settled = double.NegativeInfinity;
            }
            if (body == null || !body.IsTracking || body.SampleTime == p.LastSample) return;
            p.LastSample = body.SampleTime;
            p.Cuts.Clear();
            p.Moves.Update(body.SampleTime, body.Raw, body.Visibility, p.Cuts);
            if (Current == Phase.Showdown)
            {
                ShowdownBody(body, p.Moves, p.Cuts);
                return;
            }
            if (Current == Phase.Slice)
            {
                SliceCuts(body, p.Cuts);
                return;
            }
            int fighter = FighterOf(k);
            var view = _views[Mode == 1 ? k : 0];
            bool fighting = Current == Phase.Duel && !_paused && !UsingKeys && !Autoplay && _duel != null;
            foreach (var c in p.Cuts)
            {
                Debug.Log($"[Sword] Player {k + 1} cut {c.Cut} from {(c.From < 0 ? "left" : "right")} {c.Speed:0.0} torso/s dir ({c.Direction.x:0.00}, {c.Direction.y:0.00})");
                if (!fighting && Current != Phase.Duel) view?.Stroke(c.Cut, c.From);   // practice on the map
            }
            if (!fighting) return;
            double nowUnix = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            double age = Math.Max(0.0, Math.Min(0.35, nowUnix - body.SampleTime));
            double at = _duel.Time - age;
            foreach (var c in p.Cuts)
            {
                double t = at - (body.SampleTime - c.Time);
                bool accepted = CanCut(fighter);
                _duel.Swing(fighter, t, c.Cut, -c.From, c.Speed);
                if (accepted) view.Stroke(c.Cut, c.From);
            }
            if (!double.IsNegativeInfinity(p.Moves.Settled))
            {
                double t = at - (body.SampleTime - p.Moves.Settled);
                p.Settled = t;
                if (_mode != 2)
                {
                    _duel.Pose(fighter, t, p.Moves.Pose);
                    _duel.SawUntil(fighter, t);
                }
            }
        }

        /// <summary>Whether a cut now would be thrown (the rules take it; the view swings).</summary>
        bool CanCut(int fighter)
        {
            if (_duel.Phase != DuelPhase.Fighting) return false;
            var f = _duel.Fighters[fighter];
            var other = _duel.Fighters[1 - fighter];
            return f.Act is not (Act.Super or Act.Frozen or Act.Falling or Act.Won or Act.Lost) && other.Act is not (Act.Falling or Act.Super);
        }

        /// <summary>Keys and the remote (no camera): cuts at once, holds for a moment.</summary>
        void ReadKeys()
        {
            var kb = Keyboard.current;
            float now = Time.time;
            if (RemoteInput.Up) _keyHighUntil = now + 0.7f;
            if (RemoteInput.Down) _keyFrontUntil = now + 0.7f;
            if (RemoteInput.Left || kb != null && kb.leftArrowKey.isPressed) { _keyLean = -1; _keyLeanUntil = now + (kb != null && kb.leftArrowKey.isPressed ? 0.05f : 0.6f); }
            if (RemoteInput.Right || kb != null && kb.rightArrowKey.isPressed) { _keyLean = 1; _keyLeanUntil = now + (kb != null && kb.rightArrowKey.isPressed ? 0.05f : 0.6f); }
            if (kb != null && kb.dKey.isPressed) _keyDuckUntil = now + 0.05f;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) _keyJumpUntil = now + 0.35f;
            if (kb != null && kb.sKey.wasPressedThisFrame) _duel.Super(0);
            void Key(Cut cut, int from)
            {
                bool accepted = CanCut(0);
                _duel.Swing(0, _duel.Time, cut, -from, 5f);
                if (accepted) _views[0].Stroke(cut, from);
            }
            if (kb != null && kb.jKey.wasPressedThisFrame) Key(Cut.Slash, -1);
            if (kb != null && kb.lKey.wasPressedThisFrame) Key(Cut.Slash, 1);
            if (kb != null && kb.kKey.wasPressedThisFrame) Key(Cut.Chop, 1);
            if (kb != null && kb.iKey.wasPressedThisFrame) Key(Cut.Cleave, 1);
            if (RemoteInput.Confirm || kb != null && kb.enterKey.wasPressedThisFrame) Key(Cut.Slash, _nextFrom = -_nextFrom);
            var shield = now < _keyHighUntil || kb != null && kb.upArrowKey.isPressed ? Guard.High
                       : now < _keyFrontUntil || kb != null && kb.downArrowKey.isPressed ? Guard.Front : Guard.Open;
            var pose = DuelPose.Keys(shield, now < _keyLeanUntil ? _keyLean : 0, now < _keyDuckUntil, now < _keyJumpUntil);
            _keyPose = pose;
            _duel.Pose(0, _duel.Time, pose);
            _duel.SawUntil(0, _duel.Time);
        }

        DuelPose _keyPose;

        DuelPose CurrentPose(int fighter)
        {
            if (fighter == 0 && Autoplay) return _autoPose;
            if (fighter == 0 && UsingKeys) return _keyPose;
            if (_mode == 2) return Merge(_players[0].Moves.Pose, _players[1].Moves.Pose);
            return _players[PlayerOf(fighter)].Moves.Pose;
        }

        // ------------------------------------------------------------------ the hero by itself (measuring)

        /// <summary>The hero duels by itself (PerfLab <c>autoplay=1</c>: a duel nobody plays, to measure the box; nothing
        /// saved): the right defence a moment after each tell (the shield where the cut comes, a lean for a power cut, a jump
        /// for a sweep), cuts when the opponent is open (two hands into a cover), the super when the power is full; the map
        /// and the results go on by themselves.</summary>
        public bool Autoplay { get; set; }
        bool _measuring;
        int _autoDuel = -1;
        DuelPose _autoPose, _autoDefence;
        double _autoNext, _autoDefendFrom = double.MaxValue, _autoDefendUntil = double.MinValue, _autoSuperUntil = double.MinValue;
        readonly System.Random _autoRng = new System.Random(20261124);
        string _perfStage = "";

        void MeasureStage(int stage)
        {
            _autoDuel = Mathf.Clamp(stage, 0, SwordCampaign.Stages.Length - 1) * SwordCampaign.FightsPerStage + SwordCampaign.FightsPerStage - 1;
            _measuring = true;
            OpenAll(Difficulty);
            _progress.Selected[_progress.Difficulty] = _autoDuel;
        }

        /// <summary>PerfLab's stage= changed while the scene is open: that place's champion, from its intro.</summary>
        void FollowPerfStage()
        {
            if (!Autoplay && PerfSwitches.Get("autoplay") == "1") Autoplay = _measuring = true;
            string s = PerfSwitches.Get("stage");
            if (s == _perfStage) return;
            _perfStage = s;
            if (!int.TryParse(s, out int stage)) return;
            MeasureStage(stage);
            if (Current == Phase.Waiting) ShowDuel(false);
            else BeginIntro(_progress.Players);
        }

        void AutoDefend(DuelEvent e)
        {
            if (e.Kind != DuelEventKind.WindUp && e.Kind != DuelEventKind.BoltThrown && e.Kind != DuelEventKind.Feint) return;
            var a = _duel.Foe.Attack;
            bool bolt = e.Kind == DuelEventKind.BoltThrown;
            if (bolt) _autoDefence = default;   // a ball: swung back (below)
            else if (a.Cut == Cut.Sweep) _autoDefence = new DuelPose { Jump = true, Lift = 0.3f };
            else if (a.Power) _autoDefence = Duel.Escape(a, 0.3f, _autoRng.Next(6));
            else if (a.Cut is Cut.Chop or Cut.Cleave) _autoDefence = new DuelPose { Shield = Guard.High };
            else _autoDefence = new DuelPose { Shield = Guard.Front };
            _autoDefendFrom = _duel.Time + (bolt ? 0.2 : 0.05);
            _autoDefendUntil = _duel.Time + (bolt ? _duel.Level.BoltFlight : _duel.Foe.ActLength + _duel.Level.StrikeTime) + 0.25;
            if (bolt) _autoBolt = _duel.BoltArrives - 0.12;
        }

        double _autoBolt = double.MaxValue;

        void ReadAutoplay()
        {
            double now = _duel.Time;
            bool defending = now <= _autoDefendUntil && now >= _autoDefendFrom;
            var pose = defending ? _autoDefence : default;
            if (_duel.Hero.Power >= 1f && !defending && _duel.Foe.Act is Act.Ready or Act.Recover or Act.Staggered) _autoSuperUntil = now + 0.35;
            if (now < _autoSuperUntil) pose.ArmsUp = true;
            if (now >= _autoBolt)
            {
                _autoBolt = double.MaxValue;
                _duel.Swing(0, now, Cut.Slash, 1, 5f);
                _views[0].Stroke(Cut.Slash, -1);
            }
            if (now >= _autoNext && CanCut(0) && !defending && now >= _autoSuperUntil)
            {
                var foe = _duel.Foe;
                bool open = foe.Act is Act.Recover or Act.Staggered or Act.Dizzy or Act.Taunt or Act.Hurt or Act.Throwing or Act.Covering
                            || foe.Act is Act.Ready or Act.Blocking && _autoRng.NextDouble() < 0.45;
                if (open)
                {
                    // where the shield isn't: across a raised one, down over an upright one, two hands into a cover
                    var cut = foe.Act == Act.Covering ? Cut.Cleave : foe.Guard == Guard.High ? Cut.Slash : foe.Guard == Guard.Front ? Cut.Chop
                            : _autoRng.NextDouble() < 0.5 ? Cut.Slash : Cut.Chop;
                    int from = _autoRng.NextDouble() < 0.5 ? -1 : 1;
                    _duel.Swing(0, now, cut, -from, 5.5f);
                    _views[0].Stroke(cut, from);
                    _autoNext = now + 0.38 + 0.25 * _autoRng.NextDouble();
                }
            }
            _autoPose = pose;
            _duel.Pose(0, now, pose);
            _duel.SawUntil(0, now);
        }

        // ------------------------------------------------------------------ what happened

        void Handle(DuelEvent e)
        {
            DuelEvents?.Invoke(e);
            if (Autoplay) AutoDefend(e);
            var target = e.Fighter >= 0 && e.Fighter < 2 ? _views[e.Fighter] : null;
            bool heroSide = e.Fighter == 0;
            switch (e.Kind)
            {
                case DuelEventKind.RoundStart:
                {
                    bool deciding = _duel.Hero.Wins == _duel.Level.RoundsToWin - 1 && _duel.Foe.Wins == _duel.Level.RoundsToWin - 1;
                    Call(SwordStrings.Round(e.Round), deciding ? SwordStrings.FinalRound : null, Sun, 1.2f, swords: true);
                    Call(SwordStrings.Fight, null, Coral, 1.0f, 150, 1.1f, gold: true);
                    GameAudio.Sfx("sword_horn", 0.85f);
                    world.ResetPlanks();
                    _splashed = false;
                    _teeterShown = false;
                    _tickSecs = -1;
                    break;
                }
                case DuelEventKind.Swung:
                    GameAudio.Sfx("sword_swish", 0.4f, 1.1f + Random.Range(-0.1f, 0.1f));
                    break;
                case DuelEventKind.Landed:
                    Landed(e, target);
                    break;
                case DuelEventKind.WindUp:
                    if (SwordCampaign.IsPower(e.Cut))
                    {
                        Call(SwordStrings.Special(e.Cut), null, Coral, 0.9f, 90, 0.25f, tint: new Color(1f, 0.5f, 0.4f));
                        GameAudio.Sfx(e.Cut == Cut.Fire ? "box_fire" : "box_power", 0.6f, 0.8f);
                    }
                    else if (_duel.Level.Difficulty == SwordDifficulty.Easy) GameAudio.Sfx("sword_alert", 0.35f, 1.1f);
                    break;
                case DuelEventKind.Strike:
                    GameAudio.Sfx("sword_swish", 0.55f, 0.85f + Random.Range(-0.06f, 0.06f));
                    break;
                case DuelEventKind.Dizzy:
                    if (target != null) PopupAt(target.HeadPosition + Vector3.up * 0.6f, SwordStrings.Dizzy, Sun);
                    GameAudio.Sfx("fly_star", 0.6f, 1.3f);
                    world.CheerCrowd(0.6f);
                    break;
                case DuelEventKind.Defends:
                    GameAudio.Sfx(e.Outcome == Outcome.Missed ? "sword_swish" : "sword_block", 0.35f, 1.3f);
                    break;
                case DuelEventKind.Taunt:
                    GameAudio.Sfx("arcade_boing", 0.35f, 1.2f);
                    break;
                case DuelEventKind.Covers:
                    if (!_coverTipShown && _duel.Level.Difficulty != SwordDifficulty.Hard && _mode != 1)
                    {
                        _coverTipShown = true;
                        Tip(SwordStrings.TwoHandsTip);
                    }
                    break;
                case DuelEventKind.Clash:
                {
                    var at = (_views[0].SwordMiddle + _views[1].SwordMiddle) * 0.5f;
                    _fx.Clang(at);
                    GameAudio.Sfx("sword_clang", 0.95f, 1f + Random.Range(-0.08f, 0.08f));
                    _shake = Mathf.Max(_shake, 0.18f);
                    HitStop(0.07f);
                    SlowMotion(0.5f, 0.32f);
                    break;
                }
                case DuelEventKind.Teeter:
                    if (target != null && (heroSide || _mode == 1) && !_teeterShown)
                    {
                        _teeterShown = true;
                        PopupAt(target.HeadPosition + Vector3.up * 0.5f, SwordStrings.Teeter, Coral);
                    }
                    GameAudio.Sfx("arcade_boing", 0.3f, 0.7f);
                    // Wii's crowd gasps as someone reaches the edge
                    GameAudio.Sfx("box_ooh", 0.45f, 1.05f);
                    world.CheerCrowd(0.3f);
                    break;
                case DuelEventKind.RingOut:
                    GameAudio.Sfx("sword_whoa", 0.45f);   // a slide whistle: a pure tone, ~3x the loudness of the other sounds at the same peak
                    GameAudio.Sfx("box_cheer", 0.55f);    // Wii's "last hit" roar from the stands
                    world.CheerCrowd(1f);
                    SlowMotion(0.45f, 0.9f);
                    Call(SwordStrings.IntoThe(world.Place), null, heroSide ? Coral : Sun, 1.6f, 130, 0.6f,
                         tint: world.Place == 3 ? new Color(1f, 0.82f, 0.96f) : new Color(0.55f, 0.86f, 1f));
                    _ringOutAt = Time.unscaledTime;
                    break;
                case DuelEventKind.SuddenDeath:
                    Call(SwordStrings.SuddenDeath, null, Coral, 1.8f, 84, tint: new Color(1f, 0.58f, 0.3f));
                    GameAudio.Sfx("sword_crumble", 0.9f);
                    _shake = Mathf.Max(_shake, 0.3f);
                    break;
                case DuelEventKind.GuardBroken:
                    if (target != null) PopupAt(target.ShieldCentre + Vector3.up * 0.3f, SwordStrings.GuardBroken, Coral);
                    GameAudio.Sfx("sword_block", 0.8f, 0.7f);
                    break;
                case DuelEventKind.Recoil:
                    // Wii's recoil: the cutter's blade bounces off the shield and is thrown back (the blocker's moment)
                    target?.Recoil();
                    GameAudio.Sfx("sword_bounce", 0.7f, (heroSide && _mode != 1 ? 1.08f : 0.92f) + Random.Range(-0.05f, 0.05f));
                    break;
                case DuelEventKind.Feint:
                    // the opponent's blade turns mid wind-up: a quick whip, and (once a duel, not on Hard) a word
                    GameAudio.Sfx("sword_swish", 0.5f, 1.35f);
                    if (!_feintTipShown && _mode != 1)
                    {
                        _feintTipShown = true;
                        PopupAt(_views[1].HeadPosition + Vector3.up * 0.45f, SwordStrings.Feint, Coral);
                        Tip(SwordStrings.FeintTip);
                    }
                    break;
                case DuelEventKind.PowerFull:
                    GameAudio.Sfx("box_power", 0.8f);
                    if (_mode != 1 && e.Fighter == 0) Call(SwordStrings.PowerFull, null, Sun, 1.8f, 70, 0.4f, tint: Sun);
                    break;
                case DuelEventKind.SuperStart:
                    GameAudio.Sfx("box_super", 1f);
                    Call(SwordStrings.Super, null, Sun, 1.3f, 140, gold: true);
                    break;
                case DuelEventKind.SuperHit:
                {
                    var foe = _views[1 - e.Fighter];
                    GameAudio.Sfx("sword_hit", 1f, 0.8f);
                    _fx.Hit(foe.ChestPosition, true, Sun, "bam", 1.6f);
                    _fx.Shockwave(foe.ChestPosition, Sun);
                    foe.Hurt(0, 1f);
                    _shake = 0.8f;
                    _superFlash = 1f;
                    HitStop(0.16f);
                    world.CheerCrowd(1f);
                    break;
                }
                case DuelEventKind.BoltThrown:
                    GameAudio.Sfx("box_zap", 0.8f);
                    break;
                case DuelEventKind.BoltAt:
                {
                    var hero = _views[0];
                    if (e.Outcome == Outcome.Returned)
                    {
                        GameAudio.Sfx("fly_return", 0.9f);
                        PopupAt(hero.HeadPosition + Vector3.up * 0.4f + Vector3.forward * 0.5f, SwordStrings.Returned, Sun);
                    }
                    else if (e.Outcome == Outcome.Hit)
                    {
                        GameAudio.Sfx("sword_hit", 0.8f, 0.7f);
                        _fx.Hit(hero.ChestPosition, true, new Color(0.5f, 0.85f, 1f), "bam");
                        hero.Hurt(0, 1f);
                        _shake = 0.5f;
                        _hurtFlash = 0.6f;
                    }
                    else
                    {
                        GameAudio.Sfx("whoosh", 0.6f, 0.8f);
                        PopupAt(hero.HeadPosition + Vector3.up * 0.3f + Vector3.forward * 0.4f, SwordStrings.Dodged, Leaf);
                    }
                    break;
                }
                case DuelEventKind.BoltBack:
                    HitStop(0.08f);
                    GameAudio.Sfx("sword_hit", 1f, 0.75f);
                    _fx.Hit(_views[1].ChestPosition, true, new Color(0.5f, 0.85f, 1f), "bam");
                    _views[1].Hurt(0, 1f);
                    break;
                case DuelEventKind.RoundEnd:
                    GameAudio.Sfx("box_bell", 0.75f);
                    if (_duel.Phase != DuelPhase.Over)
                        Call(_mode == 1 ? SwordStrings.RoundTo(SwordStrings.Player(e.Fighter + 1)) : e.Fighter == 0 ? SwordStrings.RoundYours : SwordStrings.RoundTheirs,
                             null, e.Fighter == 0 ? Sun : Coral, 1.8f, 100, 0.9f, gold: e.Fighter == 0 || _mode == 1, tint: new Color(1f, 0.55f, 0.48f));
                    break;
                case DuelEventKind.Rest:
                    Call(SwordStrings.Rest, null, Sky, 1.8f, 70);
                    // the one who fell is back on the platform: a puff where they land
                    if (_duel.Faller >= 0 && _views[_duel.Faller] != null)
                    {
                        float z = (_duel.Faller == 0 ? -0.5f : 0.5f) * _duel.Level.Gap;
                        _fx.Whoosh(new Vector3(0f, SwordWorld.PlatformY + 0.6f, z));
                        GameAudio.Sfx("sword_poof", 0.6f);
                    }
                    break;
                case DuelEventKind.Over:
                {
                    GameAudio.StopMusic(0.6f);
                    bool heroWon = e.Fighter == 0;
                    string text = _mode == 1 ? SwordStrings.PlayerWon(e.Fighter + 1) : heroWon ? (_mode == 2 ? SwordStrings.WeWon : SwordStrings.YouWon) : SwordStrings.YouLost;
                    Call(text, heroWon || _mode == 1 ? SwordStrings.ByRingOut : null, heroWon || _mode == 1 ? Sun : Coral, 3.4f, 140, 0.4f,
                         gold: heroWon || _mode == 1, tint: new Color(1f, 0.5f, 0.45f));
                    _views[e.Fighter]?.Cheer(4f);
                    world.CheerCrowd(1f);
                    break;
                }
            }
        }

        /// <summary>A cut arrived at fighter <see cref="DuelEvent.Fighter"/>.</summary>
        void Landed(DuelEvent e, FighterView target)
        {
            if (target == null) return;
            var attacker = _views[e.Attacker];
            bool atHero = e.Fighter == 0 && _mode != 1;
            var at = target.ChestPosition + Vector3.up * 0.15f;
            switch (e.Outcome)
            {
                case Outcome.Hit:
                case Outcome.Interrupted:
                case Outcome.Broken:
                {
                    // Wii's three hit classes: a light cut a small spark and a short stop, a hard one its sting, a bigger
                    // burst, a longer stop and the crowd
                    bool hard = e.Class == HitClass.Big;
                    bool big = hard || e.Counter || e.CoverBroken || e.Outcome == Outcome.Broken || SwordCampaign.IsPower(e.Cut) || e.Combo >= 3;
                    bool light = e.Class == HitClass.Small && !big;
                    if (hard) GameAudio.Sfx("sword_hit_big", atHero ? 0.7f : 0.8f, 1f + Random.Range(-0.05f, 0.05f));
                    else GameAudio.Sfx(big ? "sword_hit" : "sword_hurt", big ? 0.95f : light ? 0.6f : 0.8f, (light ? 1.12f : 1f) + Random.Range(-0.08f, 0.08f));
                    _fx.Hit(at, big, atHero ? Coral : big ? Sun : Color.white, big ? (e.CoverBroken || e.Outcome == Outcome.Broken ? "bam" : "zing") : "", big ? 1.1f : 0.8f);
                    target.Hurt(e.Side, big ? 1f : 0.65f);
                    if (e.Counter) PopupAt(at + Vector3.up * 0.6f, SwordStrings.Counter, Sun);
                    else if (e.CoverBroken || e.Outcome == Outcome.Broken) PopupAt(at + Vector3.up * 0.6f, SwordStrings.CoverBroken, Sun);
                    else if (e.Outcome == Outcome.Interrupted) PopupAt(at + Vector3.up * 0.6f, SwordStrings.Interrupted, Sun);
                    else if (e.Combo >= 3) PopupAt(at + Vector3.up * 0.5f, $"{e.Combo}x", Color.white);
                    _blockedInRow = 0;
                    HitStop(hard ? 0.11f : big ? 0.09f : light ? 0.035f : 0.05f);
                    if (big) _fx.Shockwave(at, atHero ? Coral : Sun);
                    _shake = Mathf.Max(_shake, atHero ? (big ? 0.6f : light ? 0.25f : 0.35f) : hard ? 0.3f : big ? 0.22f : light ? 0.06f : 0.1f);
                    _kick = Mathf.Max(_kick, atHero ? 0f : big ? 1f : light ? 0.3f : 0.5f);
                    if (atHero) _hurtFlash = big ? 0.6f : 0.4f;
                    if (hard) world.CheerCrowd(0.7f);
                    else if (big) world.CheerCrowd(0.45f);
                    break;
                }
                case Outcome.Blocked:
                {
                    var shield = target.ShieldCentre;
                    GameAudio.Sfx("sword_block", 0.75f, 1f + Random.Range(-0.08f, 0.08f));
                    _fx.Clang(shield, burst: atHero);
                    _fx.Block(shield);
                    target.Blocked();
                    HitStop(0.04f);
                    if (atHero) PopupAt(shield + Vector3.up * 0.35f, SwordStrings.Blocked, Sky);
                    else if (_mode != 1 && ++_blockedInRow >= 4 && _duel.Level.Difficulty != SwordDifficulty.Hard)
                    {
                        _blockedInRow = 0;
                        var foe = _duel.Foe;
                        Tip(foe.Act == Act.Covering ? SwordStrings.TwoHandsTip : foe.Guard == Guard.High ? SwordStrings.HighShieldTip : SwordStrings.FrontShieldTip);
                    }
                    _shake = Mathf.Max(_shake, 0.1f);
                    break;
                }
                case Outcome.Dodged:
                    // Wii's moment: time slows, a whoosh, the attacker off balance in front of you: cut back!
                    GameAudio.Sfx("whoosh", 0.8f, 1.0f);
                    _fx.Whoosh(target.HeadPosition);
                    PopupAt(target.HeadPosition + Vector3.up * 0.35f, SwordStrings.Dodged, Leaf);
                    if (atHero || _mode == 1) { SlowMotion(0.4f, 0.55f); _dodgeFlash = 1f; }
                    break;
                case Outcome.Clashed:
                {
                    var mid = (attacker.SwordMiddle + target.SwordMiddle) * 0.5f;
                    _fx.Clang(mid);
                    GameAudio.Sfx("sword_clang", 0.95f, 1f + Random.Range(-0.08f, 0.08f));
                    attacker.Blocked();
                    target.Blocked();
                    HitStop(0.06f);
                    _shake = Mathf.Max(_shake, 0.18f);
                    break;
                }
                case Outcome.Returned:
                    GameAudio.Sfx("fly_return", 0.8f);
                    break;
                default:
                    GameAudio.Sfx("sword_swish", 0.5f, 0.9f);
                    break;
            }
        }

        float _ringOutAt = -10f;

        void SlowMotion(float factor, float seconds)
        {
            _slowMo = factor;
            _slowUntil = Time.unscaledTime + seconds;
        }

        float _hitStopUntil;

        /// <summary>The duel frozen for <paramref name="seconds"/> (real time): a blow that lands, a block, blades meeting
        /// (the console polish: every acclaimed fighting game stops the frame a moment on impact; the sparks fly on).</summary>
        void HitStop(float seconds) => _hitStopUntil = Mathf.Max(_hitStopUntil, Time.unscaledTime + seconds);

        void Tip(string text)
        {
            _tip = text;
            _tipUntil = Time.time + 3.5f;
        }

        /// <summary>A call in the middle of the screen in the lettering: <paramref name="swords"/> crossed swords behind it
        /// (the round's), <paramref name="gold"/> the gold letters, else the white ones in <paramref name="tint"/> (white by
        /// default); <paramref name="colour"/> the burst's behind a big one and the line under it.</summary>
        void Call(string text, string sub, Color colour, float life, int size = 120, float delay = 0f, bool swords = false, bool gold = false,
                  Color? tint = null) =>
            _calls.Add((text, sub, colour, Time.time + delay, life, size, swords, gold, tint ?? Color.white));

        void PopupAt(Vector3 at, string text, Color colour) => _popups.Add(new Popup { World = at, Text = text, Color = colour });

        void UpdatePopups(float dt)
        {
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                _popups[i].Age += dt;
                _popups[i].World += Vector3.up * dt * 0.35f;
                if (_popups[i].Age > 1.2f) _popups.RemoveAt(i);
            }
            for (int i = _calls.Count - 1; i >= 0; i--)
                if (Time.time - _calls[i].at > _calls[i].life) _calls.RemoveAt(i);
            _hurtFlash = Mathf.MoveTowards(_hurtFlash, 0f, dt * 1.6f);
            _dodgeFlash = Mathf.MoveTowards(_dodgeFlash, 0f, dt * 2.2f);
            _superFlash = Mathf.MoveTowards(_superFlash, 0f, Time.unscaledDeltaTime * 3f);
        }
    }
}
