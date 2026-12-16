using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace MoveIt.Games.Boxing
{
    /// <summary>
    /// Superboks!'s trainings (2026-12-07, after Wii Sports Boxing's three: docs/wii-boxing.md "Training"): chosen on the
    /// map's first row (the climb, or one of the drills), played in the gym's ring with the referee as the coach, the
    /// view the fight's (behind the see-through hero). The rules are <see cref="Drill"/>'s; what it looks like
    /// <see cref="TrainingView"/>; each drill's best and its medal kept in <see cref="BoxingProgress"/>. The climb, its
    /// stars, belts and difficulties are untouched.
    /// <list type="bullet">
    /// <item><b>Dodging</b>: lean or duck out of the way of the coach's balls, until the third one hits.</item>
    /// <item><b>The mitts</b>: punch the open mitt with its hand and its punch, not the closed one, for a minute.</item>
    /// <item><b>The sandbag</b>: as many and as hard as you can for half a minute; then it flies off.</item>
    /// </list>
    /// Keys without a camera: ← → lean, ↓ duck; J K straights, U I hooks, N M uppercuts (left, right); the remote's OK punches
    /// the open mitt / the bag, its arrows lean and duck. PerfLab <c>drill=0|1|2</c> (with <c>autoplay=1</c>) plays a drill by
    /// itself, again and again, nothing saved.
    /// </summary>
    public sealed partial class BoxingGame
    {
        enum DrillStage { None, Play, Result }

        DrillStage _drillStage;
        Drill _drill;
        TrainingView _training;
        bool _drillNewBest;
        int _drillBestBefore;
        float _drillOverAt = -1f;
        string _perfDrill = "";

        /// <summary>The drill being played (or just played; null in the climb).</summary>
        public Drill Drill => _drill;
        /// <summary>A drill is on (playing or its results).</summary>
        public bool InDrill => _drillStage != DrillStage.None;
        public bool DrillResults => _drillStage == DrillStage.Result;
        /// <summary>Every event of a drill (tests and logs).</summary>
        public event Action<DrillEvent> DrillEvents;
        /// <summary>The map's first row: a drill chosen (else the climb).</summary>
        bool DrillChosen => _progress.Mode >= 0;
        DrillKind ChosenDrill => (DrillKind)Mathf.Clamp(_progress.Mode, 0, BoxingProgress.DrillCount - 1);

        TrainingView Training => _training != null ? _training : _training = TrainingView.Create(world.transform, art, _fx, _referee);

        /// <summary>The hero's head where it stands (world): the balls fly at it, the mitts are held round it.</summary>
        Vector3 HeroHead => _hero.transform.position + Vector3.up * (1.06f * HeroSize);

        // ------------------------------------------------------------------ starting and ending

        /// <summary>Test hook and the map's start: <paramref name="kind"/> in the gym, from "ready?".</summary>
        public void BeginDrill(DrillKind kind)
        {
            _progress.Mode = (int)kind;
            if (world.Stage != 0) world.Build(0);
            if (_foe != null) _foe.gameObject.SetActive(false);
            _bout = null;
            _calls.Clear();
            _popups.Clear();
            _drill = Drill.Create(kind, Environment.TickCount);
            Training.Begin(_drill);
            _moves.Recenter();
            _drillStage = DrillStage.Play;
            _drillOverAt = -1f;
            _drillNewBest = false;
            _hitStopUntil = 0f;
            _slowMo = 1f;
            _autoNextPunch = 0;
            _autoDodgeFrom = double.MaxValue;
            SetPhase(Phase.Fight);
            GameAudio.PlayMusic("boxing");
            GameAudio.Sfx("ready", 0.7f);
            if (_input != null && PlayerGate.State(_input) != GateState.NoService) _input.PreferBody();
            Call(BoxingStrings.DrillName(kind), BoxingStrings.DrillReady, Sun, Drill.StartSeconds - 0.2f, 120);
            Debug.Log($"[Boxing] Training {kind}");
        }

        /// <summary>Back to the map from a drill (the climb's fight or the drill chosen there).</summary>
        void EndTraining()
        {
            _drillStage = DrillStage.None;
            _drill = null;
            _training?.End();
            _referee.Reset(BoxingWorld.RingHeight);
            if (_foe != null) _foe.gameObject.SetActive(true);
            ShowFight(SelectedFight, false);
            SetPhase(Phase.Waiting);
            GameAudio.PlayMusic("boxing_map");
        }

        void FinishDrill()
        {
            _drillStage = DrillStage.Result;
            var kind = _drill.Kind;
            _drillBestBefore = _progress.DrillBest[(int)kind];
            _drillNewBest = !_measuring && _progress.RecordDrill(kind, _drill.Score);
            Save();
            SetPhase(Phase.Result);
            GameAudio.PlayMusic("boxing", 1.5f);
            int medal = _drill.Medal;
            if (medal > 0 || _drillNewBest)
            {
                GameAudio.Jingle("jingle_win", 0.3f);
                _fx.Confetti(HeroHead + Vector3.up * 0.4f, medal >= 3 ? 220 : 120);
            }
            else GameAudio.Jingle("jingle_gameover", 0.2f);
            _hero.Cheer(medal > 0 ? 3f : 0f);
            Debug.Log($"[Boxing] Training {kind} over: score {_drill.Score}, medal {medal}, best {_progress.DrillBest[(int)kind]}" +
                      (_drill is DodgeDrill d ? $"; dodged {d.Dodges}, hit {d.Hits}, level {d.Level}" :
                       _drill is MittsDrill m ? $"; perfect {m.Perfects}, good {m.Goods}, no {m.Nos}, missed {m.Misses}" :
                       _drill is BagDrill b ? $"; punches {b.Punches}, hardest {b.Hardest}, best combo {b.BestCombo}" : ""));
        }

        // ------------------------------------------------------------------ the map

        /// <summary>The map's next row ↑ ↓ (a drill chosen: the mode, the outfit, the gloves; the fight and the difficulty
        /// are the climb's).</summary>
        Row NextRow(int step)
        {
            int n = Enum.GetValues(typeof(Row)).Length;
            int r = (int)_row;
            for (int k = 0; k < n; k++)
            {
                r = (r + step + n) % n;
                if (!DrillChosen || (Row)r is not (Row.Fight or Row.Difficulty)) break;
            }
            return (Row)r;
        }

        /// <summary>The mode row ← →: the climb, dodging, the mitts, the sandbag.</summary>
        void ChangeMode(int step)
        {
            int n = BoxingProgress.DrillCount + 1;
            _progress.Mode = (_progress.Mode + 1 + step + n) % n - 1;
            if (DrillChosen)
            {
                if (world.Stage != 0) world.Build(0);
                if (_foe != null) _foe.gameObject.SetActive(false);
            }
            else
            {
                if (_foe != null) _foe.gameObject.SetActive(true);
                ShowFight(SelectedFight, false);
            }
        }

        /// <summary>Test hook: the map's mode row set to <paramref name="mode"/> (-1 the climb, else a drill).</summary>
        public void ChooseMode(int mode)
        {
            _progress.Mode = Mathf.Clamp(mode, -1, BoxingProgress.DrillCount - 1);
            ChangeMode(0);
        }

        /// <summary>The map with a drill chosen: the hero shadow boxing, the coach where the opponent would stand, waiting.</summary>
        void DrillMapViews(float dt)
        {
            if (_foe != null && _foe.gameObject.activeSelf) _foe.gameObject.SetActive(false);
            if (world.Stage != 0) world.Build(0);
            IdleHero(dt);
            var rest = new RefereeView.CoachArm();
            _referee.FollowCoach(FoeStand(Campaign.Opponent(0)) + Vector3.forward * 0.25f, HeroHead, rest, rest, Chibi.Face.Smile, 0f, dt);
        }

        // ------------------------------------------------------------------ the frame

        /// <summary>A drill's frame (instead of the climb's phases).</summary>
        void DrillFrame(float dt)
        {
            FollowPerfDrill();
            var head = HeroHead;
            if (_drillStage == DrillStage.Result)
            {
                // the hero cheering (or not) from the front, the coach clapping beside it
                IdleHero(dt);
                Training.Follow(_drill, head, true, dt, poseCoach: false);
                // the coach behind the hero's right shoulder, clapping (in the results' shot from the front, never
                // between it and the camera)
                var clap = new RefereeView.CoachArm { Mode = 3 };
                _referee.FollowCoach(_hero.transform.localPosition + RefereeView.EndSpot, head, clap, clap, Chibi.Face.Happy, 0f, dt);
                if (_phaseTime > resultDelay)
                {
                    if (StartPressed() || Autoplay && _phaseTime > resultDelay + 1.5f) BeginDrill(_drill.Kind);
                    else if (RemoteInput.Left || RemoteInput.Right || RemoteInput.Up || RemoteInput.Down) EndTraining();
                }
                return;
            }
            _paused = !Autoplay && !UsingKeys && PlayerGate.ShouldPause(_input);
            if (_paused) return;
            if (Autoplay) DrillAutoplay();
            else if (UsingKeys) DrillKeys();
            float step = dt * (Time.unscaledTime < _hitStopUntil ? 0.03f : Time.unscaledTime < _slowUntil ? _slowMo : 1f);
            _drill.Step(step);
            foreach (var e in _drill.Events) DrillHandle(e);
            _drill.Events.Clear();
            var pose = DrillPose();
            float lean = Autoplay || UsingKeys ? Mathf.Clamp(pose.HeadX / HeroPose.KeyMove, -1f, 1f) : _moves.LeanAmount;
            float duck = Autoplay || UsingKeys ? (pose.Duck ? 1f : 0f) : pose.Duck ? 1f : Mathf.Clamp01(_moves.DuckAmount * 0.6f);
            HeroFollow(IdleBout, pose, lean, duck, step);
            bool over = _drill.Phase == DrillPhase.Over;
            Training.Follow(_drill, head, over, step);
            if (over && _drillOverAt < 0f) _drillOverAt = Time.time;
            if (_drillOverAt > 0f && Time.time - _drillOverAt > (_drill.Kind == DrillKind.Bag ? 3.2f : 1.8f)) FinishDrill();
        }

        Bout IdleBout => _idle ??= new Bout(BoxingLevel.For(BoxingDifficulty.Easy, 0), 1);

        void IdleHero(float dt)
        {
            float lean = UsingKeys ? 0f : _moves.LeanAmount;
            HeroFollow(IdleBout, UsingKeys ? HeroPose.Keys(false, 0, false) : _moves.Pose, lean, UsingKeys ? 0f : (_moves.Pose.Duck ? 1f : 0f), dt);
        }

        HeroPose DrillPose() => Autoplay ? _autoPose : UsingKeys ? _keyPose : _moves.Pose;

        /// <summary>PerfLab's drill= (with autoplay=1): that drill, again and again (nothing saved).</summary>
        void FollowPerfDrill()
        {
            string s = PerfSwitches.Get("drill");
            if (s == _perfDrill) return;
            _perfDrill = s;
            if (!int.TryParse(s, out int k)) return;
            _measuring = true;
            Autoplay |= PerfSwitches.Get("autoplay") == "1";
            BeginDrill((DrillKind)Mathf.Clamp(k, 0, BoxingProgress.DrillCount - 1));
        }

        /// <summary>The map's PerfLab start (called from the map's frame).</summary>
        void PerfDrillFromMap()
        {
            string s = PerfSwitches.Get("drill");
            if (s == _perfDrill || !int.TryParse(s, out _)) return;
            FollowPerfDrill();
        }

        // ------------------------------------------------------------------ the camera's news

        /// <summary>The camera's sample in a drill (the moves reader has read it): punches and poses to the drill with the
        /// drill time the camera saw them. True = a drill took it (the fight's reading is skipped).</summary>
        bool DrillReadBody(double sampleTime)
        {
            if (_drillStage == DrillStage.None) return false;
            bool live = _drillStage == DrillStage.Play && !_paused && !UsingKeys && !Autoplay && _drill != null;
            if (!live)
            {
                if (_drillStage == DrillStage.Result) foreach (var p in _punches) _hero.Punch(p.Right, p.Blow, p.Body);
                return true;
            }
            double nowUnix = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            double age = Math.Max(0.0, Math.Min(0.35, nowUnix - sampleTime));
            double at = _drill.Time - age;
            foreach (var p in _punches)
            {
                double t = at - (sampleTime - p.Time);
                bool counts = _drill.Phase == DrillPhase.Running && !_drill.TimeIsUp;
                _drill.Punch(t, p.Right, p.Blow, p.Body, p.Speed);
                _hero.Punch(p.Right, p.Blow, p.Body);
                if (counts) GameAudio.Sfx("box_swish", 0.3f, 1.15f + Random.Range(-0.1f, 0.1f));
            }
            if (!double.IsNegativeInfinity(_moves.Settled))
            {
                double t = at - (sampleTime - _moves.Settled);
                _drill.Pose(t, _moves.Pose);
                _drill.SawUntil(t);
            }
            return true;
        }

        /// <summary>Keys and the remote in a drill: punches at once, leans and ducks held for a moment.</summary>
        void DrillKeys()
        {
            var kb = Keyboard.current;
            float now = Time.time;
            if (RemoteInput.Left || kb != null && kb.leftArrowKey.isPressed) { _keyLean = -1; _keyLeanUntil = now + (kb != null && kb.leftArrowKey.isPressed ? 0.05f : 0.6f); }
            if (RemoteInput.Right || kb != null && kb.rightArrowKey.isPressed) { _keyLean = 1; _keyLeanUntil = now + (kb != null && kb.rightArrowKey.isPressed ? 0.05f : 0.6f); }
            if (RemoteInput.Down || kb != null && kb.downArrowKey.isPressed) _keyDuckUntil = now + (kb != null && kb.downArrowKey.isPressed ? 0.05f : 0.6f);
            void Key(bool right, Blow blow)
            {
                _drill.Punch(_drill.Time, right, blow, false, 4.5f);
                _hero.Punch(right, blow, false);
                GameAudio.Sfx("box_swish", 0.3f, 1.15f);
            }
            if (kb != null)
            {
                if (kb.jKey.wasPressedThisFrame) Key(false, Blow.Straight);
                if (kb.kKey.wasPressedThisFrame) Key(true, Blow.Straight);
                if (kb.uKey.wasPressedThisFrame) Key(false, Blow.Hook);
                if (kb.iKey.wasPressedThisFrame) Key(true, Blow.Hook);
                if (kb.nKey.wasPressedThisFrame) Key(false, Blow.Uppercut);
                if (kb.mKey.wasPressedThisFrame) Key(true, Blow.Uppercut);
            }
            if (RemoteInput.Confirm || kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                // the remote's one button: the open mitt's own punch; the bag, by turns
                if (_drill is MittsDrill m && m.Current != null && !m.Current.Resolved)
                {
                    foreach (var x in m.Current.Mitts)
                        if (x.Open && !x.Hit) { Key(x.Right, x.Blow); break; }
                }
                else Key((_nextRight ^= 1) == 1, Blow.Straight);
            }
            var pose = HeroPose.Keys(false, now < _keyLeanUntil ? _keyLean : 0, now < _keyDuckUntil);
            _keyPose = pose;
            _drill.Pose(_drill.Time, pose);
            _drill.SawUntil(_drill.Time);
        }

        // ------------------------------------------------------------------ the hero by itself (measuring, screenshots)

        double _autoNextPunch, _autoDodgeFrom = double.MaxValue, _autoDodgeUntil;
        Vector2 _autoDodge;
        int _autoThrowSeen = -1;

        void DrillAutoplay()
        {
            double now = _drill.Time;
            switch (_drill)
            {
                case DodgeDrill d:
                {
                    // a moment after a throw leaves his hand: away from a ball beside the head (or under them), held past
                    if (d.Throws != _autoThrowSeen && d.Balls.Count > d.ThrowStart && d.Balls[d.ThrowStart].State != BallState.Coming)
                    {
                        _autoThrowSeen = d.Throws;
                        int side = 0;
                        double last = 0;
                        for (int i = d.ThrowStart; i < d.Balls.Count; i++)
                        {
                            if (d.Balls[i].Offset.x != 0f) side = d.Balls[i].Offset.x > 0f ? 1 : -1;
                            last = Math.Max(last, d.Balls[i].ArrivesAt);
                        }
                        var aim = d.Balls[d.ThrowStart].Aim;
                        bool duck = _autoRng.NextDouble() < 0.25;
                        int dir = side != 0 ? -side : _autoRng.NextDouble() < 0.5 ? -1 : 1;
                        _autoDodge = duck ? new Vector2(aim.x * 0.5f, -0.24f) : new Vector2(Mathf.Clamp(aim.x + dir * 0.26f, -0.4f, 0.4f), 0f);
                        _autoDodgeFrom = now + 0.22;
                        _autoDodgeUntil = last + 0.3;
                    }
                    var want = now >= _autoDodgeFrom && now <= _autoDodgeUntil ? _autoDodge : Vector2.zero;
                    _autoHead = Vector2.MoveTowards(_autoHead, want, 2.2f * Time.deltaTime);
                    break;
                }
                case MittsDrill m:
                    if (m.Current != null && !m.Current.Resolved && now > m.Current.ShownAt + 0.45 && now >= _autoNextPunch)
                        foreach (var x in m.Current.Mitts)
                            if (x.Open && !x.Hit)
                            {
                                _drill.Punch(now, x.Right, x.Blow, false, 5f);
                                _hero.Punch(x.Right, x.Blow, false);
                                _autoNextPunch = now + 0.25;
                                break;
                            }
                    _autoHead = Vector2.zero;
                    break;
                case BagDrill _:
                    if (now >= _autoNextPunch && _drill.Phase == DrillPhase.Running && !_drill.TimeIsUp)
                    {
                        double r = _autoRng.NextDouble();
                        var blow = r < 0.7 ? Blow.Straight : r < 0.85 ? Blow.Hook : Blow.Uppercut;
                        _autoRight = !_autoRight;
                        _drill.Punch(now, _autoRight, blow, false, 4f + 2.5f * (float)_autoRng.NextDouble());
                        _hero.Punch(_autoRight, blow, false);
                        _autoNextPunch = now + 0.3 + 0.12 * _autoRng.NextDouble();
                    }
                    _autoHead = Vector2.zero;
                    break;
            }
            var pose = new HeroPose
            {
                HeadX = _autoHead.x, HeadDrop = -_autoHead.y, BodyX = _autoHead.x * 0.3f,
                Lean = Mathf.Abs(_autoHead.x) > 0.1f ? (_autoHead.x > 0f ? 1 : -1) : 0, Duck = -_autoHead.y > 0.12f,
            };
            _autoPose = pose;
            _drill.Pose(now, pose);
            _drill.SawUntil(now);
        }

        // ------------------------------------------------------------------ what happened

        void DrillHandle(DrillEvent e)
        {
            DrillEvents?.Invoke(e);
            var head = HeroHead;
            Training.Event(_drill, e, head);
            switch (e.Kind)
            {
                case DrillEventKind.Go:
                    Call(BoxingStrings.DrillGo, null, Coral, 1.2f, 150);
                    GameAudio.Sfx("sport_whistle", 0.8f);
                    break;
                case DrillEventKind.Hit:
                    _hero.Hurt(false, e.Aim.x < 0f ? -1 : 1, e.BallKind == BallKind.Bowling ? 1f : 0.7f);
                    _shake = Mathf.Max(_shake, e.BallKind == BallKind.Bowling ? 0.35f : 0.2f);
                    HitStop(0.08f);
                    Ooh(0.5f);
                    break;
                case DrillEventKind.Dodged:
                    Excite(0.08f);
                    break;
                case DrillEventKind.LevelUp:
                    Call(BoxingStrings.DrillLevel(e.Level + 1), null, Sun, 1.3f, 100);
                    GameAudio.Sfx("box_level", 0.7f);
                    break;
                case DrillEventKind.MittHit:
                {
                    var at = Training.MittPosition(e.Right ? 0 : 1) + Vector3.up * 0.25f;
                    PopupAt(at, e.Perfect ? BoxingStrings.DrillPerfect : BoxingStrings.DrillGood, e.Perfect ? Sun : Color.white);
                    HitStop(e.Perfect ? 0.06f : 0.04f);
                    Excite(e.Perfect ? 0.12f : 0.05f);
                    break;
                }
                case DrillEventKind.CallDone:
                    if (e.Combo > 0 && e.Combo % 5 == 0) Cheer(0.5f);
                    break;
                case DrillEventKind.MittNo:
                    PopupAt(Training.MittPosition(e.Right ? 0 : 1) + Vector3.up * 0.25f, BoxingStrings.DrillNo, Coral);
                    break;
                case DrillEventKind.MittMissed:
                    GameAudio.Sfx("sport_miss", 0.4f);
                    break;
                case DrillEventKind.BagHit:
                {
                    _bagLastHitAt = Time.time;
                    var at = Training.BagFront(e.Right ? 1f : -1f) + Vector3.up * 0.35f;
                    HitStop(e.Blow == Blow.Straight ? 0.03f + 0.03f * e.Power : 0.07f);
                    if (e.Combo >= 10 && e.Combo % 10 == 0) Cheer(0.55f);
                    Excite(0.04f + 0.04f * e.Power);
                    break;
                }
                case DrillEventKind.TimeUp:
                    GameAudio.Sfx("sport_whistle", 0.9f);
                    if (_drill.Kind == DrillKind.Bag)
                    {
                        Training.FlyBag(_drill.Score);
                        _shake = 0.6f;
                        SlowMotion(0.45f, 0.9f);
                        Cheer(1f);
                    }
                    Call(_drill.Kind == DrillKind.Dodge && ((DodgeDrill)_drill).Hits >= DodgeDrill.Lives ? BoxingStrings.DrillOverHits : BoxingStrings.DrillTime,
                         null, Sun, 1.8f, 120);
                    break;
            }
        }

        // ------------------------------------------------------------------ the camera

        /// <summary>The dodging's and the mitts' camera (m, from the canvas's middle like <see cref="FightCamera"/>).</summary>
        public static readonly Vector3 DrillCamera = new Vector3(1.3f, 2.05f, -2.25f), DrillLook = new Vector3(-0.05f, 0.85f, 0.35f);
        public const float DrillFov = 42f;

        /// <summary>A drill's own shots (the fight's camera otherwise): the bag flying off, from a little further back.
        /// True when it set one.</summary>
        bool DrillShot(ref Vector3 pos, ref Vector3 look, ref float fov)
        {
            if (_drillStage != DrillStage.Play || _training == null) return false;
            if (_training.BagFlying)
            {
                float u = Mathf.Clamp01(_training.BagFlyTime / 0.6f);
                var bag = _training.BagPosition - Vector3.up * BoxingWorld.RingHeight;
                pos = Vector3.Lerp(FightCamera, new Vector3(-1.9f, 1.9f, -1.8f), u * u * (3f - 2f * u));
                look = Vector3.Lerp(FightLook, new Vector3(bag.x * 0.5f, 0.9f, Mathf.Min(bag.z, 2.2f)), u);
                fov = Mathf.Lerp(FightFov, 52f, u);
                return true;
            }
            if (_drill is MittsDrill or DodgeDrill)
            {
                // three-quarters from behind on the right: the coach, his mitts and his balls beside the see-through
                // head, not behind it (straight behind, its big head hid them); following the lean a little
                pos = DrillCamera + new Vector3(_follow.x * 0.6f, -_follow.y * 0.6f, 0f);
                look = DrillLook + new Vector3(_follow.x * 0.3f, -_follow.y * 0.3f, 0f);
                fov = DrillFov;
                return true;
            }
            return false;
        }
    }
}
