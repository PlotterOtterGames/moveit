using System;
using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// Showdown (2026-12-08, after Wii Sports Resort's: docs/wii-sword.md "Speed Slice and Showdown"): chosen on the map's
    /// first row, played on the path's places (the lake, the cove, the castle, the clouds: <see cref="ShowdownLevel.Paths"/>),
    /// each a few waves of enemies along the walkway and the place's champion at its end. The rules are
    /// <see cref="Showdown"/>'s; the view is the duel's (behind the see-through hero), the enemies the chibis in the place's
    /// clothes (<see cref="ShowdownLooks"/>) leaping up out of the water and knocked back into it; the progress
    /// <see cref="ShowdownProgress"/>'s (its own PlayerPrefs key). The duel, the climb and its rewards are untouched.
    /// Keys without a camera: the duel's (J L slash, K chop, I two hands, ↑ ↓ the shields, ← → lean, space jump, D duck,
    /// S the super; the remote's OK slashes). PerfLab <c>showdown=&lt;stage&gt;</c> (with <c>autoplay=1</c>) plays that stage
    /// by itself again and again, nothing saved.
    /// </summary>
    public sealed partial class SwordGame
    {
        enum SdStage { Play, Result }

        const string ShowdownKey = "sword.showdown";
        ShowdownProgress _sdProgress;
        Showdown _sd;
        ShowdownLevel _sdLevel;
        SdStage _sdStage;
        float _sdOverAt = -1f, _sdResultTime;
        ShowdownReward _sdReward;
        bool _sdTipBounce, _sdTipCharge, _sdTipSweep, _sdTipArmour;
        string _perfShowdown = "";
        int _sdMeasureStage = -1;

        /// <summary>The Showdown stage being played (or just played; null otherwise: tests).</summary>
        public Showdown CurrentShowdown => _sd;
        public ShowdownProgress ShowdownProgress => _sdProgress;
        public ShowdownReward LastShowdownReward => _sdReward;
        public bool ShowdownResults => Current == Phase.Showdown && _sdStage == SdStage.Result;
        /// <summary>Every event of a Showdown stage (tests and logs).</summary>
        public event Action<ShowdownEvent> ShowdownEvents;

        /// <summary>The stage chosen on the map at this difficulty.</summary>
        int ShowdownStageNow => _sdProgress != null ? Mathf.Clamp(_sdProgress.Selected[_progress.Difficulty], 0, ShowdownProgress.Stages - 1) : 0;
        /// <summary>The chosen stage's boss: its place's champion.</summary>
        OpponentProfile ShowdownBossNow => SwordCampaign.Stages[ShowdownStageNow].Opponents[SwordCampaign.FightsPerStage - 1];

        /// <summary>The scene's start: the progress, PerfLab's <c>showdown=</c>.</summary>
        void ShowdownStart()
        {
            _sdProgress = ShowdownProgress.Load(PlayerPrefs.GetString(ShowdownKey, ""));
            _perfShowdown = PerfSwitches.Get("showdown");
            if (int.TryParse(_perfShowdown, out int stage)) MeasureShowdown(stage);
        }

        void MeasureShowdown(int stage)
        {
            _sdMeasureStage = Mathf.Clamp(stage, 0, ShowdownProgress.Stages - 1);
            _measuring = true;
            _progress.Game = 2;
            for (int s = 0; s < _sdMeasureStage; s++)
                if (!_sdProgress.Cleared(Difficulty, s)) _sdProgress.SetStars(Difficulty, s, 1);
            _sdProgress.Selected[_progress.Difficulty] = _sdMeasureStage;
        }

        void SaveShowdown()
        {
            if (!Saving || _measuring) return;
            PlayerPrefs.SetString(ShowdownKey, _sdProgress.Save());
            PlayerPrefs.Save();
        }

        /// <summary>The map's ← → on the stage row: the next or the last stage opened at this difficulty.</summary>
        bool ShowdownStep(int step)
        {
            int next = Mathf.Clamp(ShowdownStageNow + step, 0, ShowdownProgress.Stages - 1);
            if (next == ShowdownStageNow || !_sdProgress.Unlocked(Difficulty, next)) return false;
            _sdProgress.Selected[_progress.Difficulty] = next;
            SaveShowdown();
            return true;
        }

        /// <summary>Test hook: Showdown chosen on the map at <paramref name="difficulty"/>, stage <paramref name="stage"/>
        /// (opened).</summary>
        public void ChooseShowdown(SwordDifficulty difficulty, int stage)
        {
            _progress.Game = 2;
            _progress.Players = 0;
            _progress.Difficulty = (int)difficulty;
            for (int s = 0; s < stage; s++)
                if (!_sdProgress.Cleared(difficulty, s)) _sdProgress.SetStars(difficulty, s, 1);
            _sdProgress.Selected[(int)difficulty] = Mathf.Clamp(stage, 0, ShowdownProgress.Stages - 1);
            ShowDuel(false);
        }

        // ------------------------------------------------------------------ starting and ending

        /// <summary>Test hook and the map's start: the chosen stage, from its first wave's call.</summary>
        public void BeginShowdown()
        {
            int stage = ShowdownStageNow;
            _mode = 0;
            _duel = null;
            _calls.Clear();
            _popups.Clear();
            world.ResetPlanks();
            ShowDuel(false);
            if (_views[1] != null) _views[1].gameObject.SetActive(false);
            ClearEnemies();
            _sdLevel = ShowdownLevel.For(Difficulty, stage);
            _sd = new Showdown(_sdLevel, Environment.TickCount);
            foreach (var p in _players) p.Moves.Recenter();
            _slots.Recenter();
            _sdStage = SdStage.Play;
            _sdOverAt = -1f;
            _sdReward = null;
            _sdTipBounce = _sdTipCharge = _sdTipSweep = _sdTipArmour = false;
            _hitStopUntil = 0f;
            _slowMo = 1f;
            _splashed = false;
            _sdAutoNext = 0;
            _sdAutoFrom = double.MaxValue;
            _sdAutoUntil = double.MinValue;
            if (_views[0] != null) _views[0].transform.localPosition = new Vector3(0f, SwordWorld.PlatformY, ShowdownLevel.HeroZ);
            PrepareLooks(stage);
            SetPhase(Phase.Showdown);
            _camStarted = false;
            GameAudio.PlayMusic(DuelSong(world.Place));
            GameAudio.Sfx("ready", 0.7f);
            Call(ShowdownStrings.Title, SwordStrings.Stage(stage), Sun, 1.9f, 130, gold: true);
            if (_input != null && PlayerGate.State(_input) != GateState.NoService) _input.PreferBody();
            Debug.Log($"[Sword] Showdown stage {stage} ({SwordStrings.Stage(stage)}) at {Difficulty}: strength {_sdLevel.Strength:0.00}, " +
                      $"{_sdLevel.EnemyCount} enemies in {_sdLevel.Waves.Length} waves, the boss {_sdLevel.Boss.Id} ({_sdLevel.BossLife} cuts), hearts {_sdLevel.Hearts}");
        }

        /// <summary>The stage over: the progress recorded, the results.</summary>
        void FinishShowdown()
        {
            _sdOverAt = -1f;
            _sdStage = SdStage.Result;
            _sdResultTime = 0f;
            bool won = _sd.Won;
            int stage = _sdLevel.Stage;
            _sdReward = _measuring ? new ShowdownReward { Won = won, Stars = _sd.Stars }
                : _sdProgress.Record(Difficulty, stage, won, _sd.Stars, _sd.BestCombo);
            SaveShowdown();
            if (won)
            {
                GameAudio.Jingle("jingle_win", 0.3f);
                _fx.Confetti(_views[0].HeadPosition + Vector3.up * 0.4f, _sdReward.PathDone ? 240 : 140);
                world.CheerCrowd(1f);
                _views[0].Cheer(4f);
            }
            else GameAudio.Jingle("jingle_gameover", 0.2f);
            Debug.Log($"[Sword] Showdown stage {stage} over: {(won ? "cleared" : "lost")} at wave {_sd.Wave + 1}, {_sd.Stars} stars, " +
                      $"{_sd.Time:0} s; down {_sd.KnockedOut}/{_sdLevel.EnemyCount}, cuts {_sd.Landed}/{_sd.Thrown} (bounced {_sd.Bounced}, " +
                      $"dropped in a recoil {_sd.Recoiling}), their cuts {_sd.EnemyAttacks}: blocked {_sd.Blocks}, dodged {_sd.Dodges}, hit {_sd.HitsTaken}; " +
                      $"hearts lost {_sd.HeartsLost}, best combo {_sd.BestCombo}, counters {_sd.Counters}, hard cuts {_sd.BigHits}, " +
                      $"supers {_sd.Supers}, balloons {_sd.BalloonsPopped}");
        }

        /// <summary>Back to the map (the duel's opponent standing again).</summary>
        void EndShowdown()
        {
            ClearEnemies();
            if (_views[1] != null) _views[1].gameObject.SetActive(true);
            _portraits.Forget(1);
            _sdStage = SdStage.Play;
            ShowDuel(false);
            SetPhase(Phase.Waiting);
            GameAudio.PlayMusic("sword_map");
        }

        // ------------------------------------------------------------------ the frame

        void ShowdownFrame(float dt)
        {
            FollowPerfShowdown();
            if (_sd == null) return;
            BuildALook();
            if (_sdStage == SdStage.Result)
            {
                _sdResultTime += dt;
                ShowdownViews(dt);
                if (_sdResultTime > resultDelay)
                {
                    if (ReadyToGo(0, out _) || Autoplay && _sdResultTime > resultDelay + 1.5f)
                    {
                        // cleared: the next stage (the map moved on); lost: the same again (measuring: the same stage)
                        if (_sdMeasureStage >= 0) _sdProgress.Selected[_progress.Difficulty] = _sdMeasureStage;
                        BeginShowdown();
                    }
                    else if (RemoteInput.Left || RemoteInput.Right || RemoteInput.Up || RemoteInput.Down) EndShowdown();
                }
                return;
            }
            _paused = !Autoplay && !UsingKeys && PlayerGate.ShouldPause(_input);
            if (_paused)
            {
                ShowdownViews(0f);
                return;
            }
            if (Autoplay) ShowdownAutoplay();
            else if (UsingKeys) ShowdownKeys();
            float step = dt * (Time.unscaledTime < _hitStopUntil ? 0.03f : Time.unscaledTime < _slowUntil ? _slowMo : 1f);
            _sd.Step(step);
            foreach (var e in _sd.Events) ShowdownHandle(e);
            _sd.Events.Clear();
            ShowdownViews(step);
            if (_sd.Phase == ShowdownPhase.Over && _sdOverAt < 0f) _sdOverAt = Time.time;
            if (_sdOverAt > 0f && Time.time - _sdOverAt > 3.4f) FinishShowdown();
        }

        /// <summary>PerfLab's showdown= changed while the scene is open: that stage, from its start.</summary>
        void FollowPerfShowdown()
        {
            string s = PerfSwitches.Get("showdown");
            if (s == _perfShowdown) return;
            _perfShowdown = s;
            if (!int.TryParse(s, out int stage)) return;
            MeasureShowdown(stage);
            BeginShowdown();
        }

        /// <summary>A camera sample's cuts and pose (ReadBody): the cuts to the rules with the stage time the camera saw them,
        /// the pose, how far the camera has told everything.</summary>
        void ShowdownBody(Body body, DuelMoves moves, List<SwordCut> cuts)
        {
            foreach (var c in cuts)
                Debug.Log($"[Sword] Showdown cut {c.Cut} from {(c.From < 0 ? "left" : "right")} {c.Speed:0.0} torso/s");
            bool playing = _sd != null && _sdStage == SdStage.Play && !_paused && !UsingKeys && !Autoplay;
            if (!playing)
            {
                foreach (var c in cuts) if (_sdStage == SdStage.Result) _views[0]?.Stroke(c.Cut, c.From);
                return;
            }
            double nowUnix = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            double age = Math.Max(0.0, Math.Min(0.35, nowUnix - body.SampleTime));
            double at = _sd.Time - age;
            foreach (var c in cuts)
            {
                double t = at - (body.SampleTime - c.Time);
                bool accepted = t >= _sd.RecoilUntil && _sd.HeroAct != Act.Super && _sd.Phase != ShowdownPhase.Over;
                _sd.Swing(t, c.Cut, -c.From, c.Speed);
                if (accepted) _views[0].Stroke(c.Cut, c.From);
            }
            if (!double.IsNegativeInfinity(moves.Settled))
            {
                double t = at - (body.SampleTime - moves.Settled);
                _sd.Pose(t, moves.Pose);
                _sd.SawUntil(t);
            }
        }

        /// <summary>Keys and the remote (no camera): the duel's.</summary>
        void ShowdownKeys()
        {
            var kb = Keyboard.current;
            float now = Time.time;
            if (RemoteInput.Up) _keyHighUntil = now + 0.7f;
            if (RemoteInput.Down) _keyFrontUntil = now + 0.7f;
            if (RemoteInput.Left || kb != null && kb.leftArrowKey.isPressed) { _keyLean = -1; _keyLeanUntil = now + (kb != null && kb.leftArrowKey.isPressed ? 0.05f : 0.6f); }
            if (RemoteInput.Right || kb != null && kb.rightArrowKey.isPressed) { _keyLean = 1; _keyLeanUntil = now + (kb != null && kb.rightArrowKey.isPressed ? 0.05f : 0.6f); }
            if (kb != null && kb.dKey.isPressed) _keyDuckUntil = now + 0.05f;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) _keyJumpUntil = now + 0.35f;
            if (kb != null && kb.sKey.wasPressedThisFrame) _sd.Super();
            void Key(Cut cut, int from)
            {
                bool accepted = _sd.Time >= _sd.RecoilUntil && _sd.HeroAct != Act.Super;
                _sd.Swing(_sd.Time, cut, -from, 5f);
                if (accepted) _views[0].Stroke(cut, from);
            }
            if (kb != null && kb.jKey.wasPressedThisFrame) Key(Cut.Slash, -1);
            if (kb != null && kb.lKey.wasPressedThisFrame) Key(Cut.Slash, 1);
            if (kb != null && kb.kKey.wasPressedThisFrame) Key(Cut.Chop, 1);
            if (kb != null && kb.iKey.wasPressedThisFrame) Key(Cut.Cleave, 1);
            if (RemoteInput.Confirm || kb != null && kb.enterKey.wasPressedThisFrame) Key(Cut.Slash, _nextFrom = -_nextFrom);
            var shield = now < _keyHighUntil || kb != null && kb.upArrowKey.isPressed ? Guard.High
                       : now < _keyFrontUntil || kb != null && kb.downArrowKey.isPressed ? Guard.Front : Guard.Open;
            _keyPose = DuelPose.Keys(shield, now < _keyLeanUntil ? _keyLean : 0, now < _keyDuckUntil, now < _keyJumpUntil);
            _sd.Pose(_sd.Time, _keyPose);
            _sd.SawUntil(_sd.Time);
        }

        // ------------------------------------------------------------------ the hero by itself (measuring)

        double _sdAutoNext, _sdAutoFrom = double.MaxValue, _sdAutoUntil = double.MinValue, _sdAutoSuper = double.MinValue;
        DuelPose _sdAutoDefence;

        /// <summary>The hero plays by itself (PerfLab autoplay=1, the box's measurements): the right defence after each tell,
        /// cuts where a shield isn't (two hands into a guard now and then), the balloons, the super.</summary>
        void ShowdownAutoplay()
        {
            double now = _sd.Time;
            bool defending = now >= _sdAutoFrom && now <= _sdAutoUntil;
            var pose = defending ? _sdAutoDefence : default;
            int on = 0;
            foreach (var en in _sd.Enemies) if (en.Place is EnemyPlace.Queued or EnemyPlace.Engaged) on++;
            if (_sd.Power >= 1f && !defending && (on >= 3 || _sd.Engaged != null && _sd.Engaged.Boss)) _sdAutoSuper = now + 0.35;
            if (now < _sdAutoSuper) pose.ArmsUp = true;
            if (now >= _sdAutoNext && !defending && now >= _sdAutoSuper && now >= _sd.RecoilUntil)
            {
                var e = _sd.Engaged;
                bool balloon = false;
                foreach (var b in _sd.Balloons) if (!b.Popped && b.Height >= Showdown.BalloonReach) balloon = true;
                if (e != null && e.Place == EnemyPlace.Engaged || balloon)
                {
                    var guard = e != null && e.HasShield && e.Act is Act.Ready or Act.Recover or Act.WindUp ? e.Guard : Guard.Open;
                    var cut = guard == Guard.High ? Cut.Slash : guard == Guard.Front ? (_autoRng.NextDouble() < 0.3 ? Cut.Cleave : Cut.Chop)
                            : _autoRng.NextDouble() < 0.5 ? Cut.Slash : Cut.Chop;
                    int from = _autoRng.NextDouble() < 0.5 ? -1 : 1;
                    _sd.Swing(now, cut, -from, 4.5f + 3.5f * (float)_autoRng.NextDouble());
                    _views[0].Stroke(cut, from);
                    _sdAutoNext = now + 0.45 + 0.3 * _autoRng.NextDouble();
                }
            }
            _autoPose = pose;
            _sd.Pose(now, pose);
            _sd.SawUntil(now);
        }

        void ShowdownAutoDefend(ShowdownEvent ev)
        {
            if (ev.Kind != ShowdownEventKind.WindUp) return;
            var e = _sd.Find(ev.Enemy);
            if (e == null) return;
            var a = e.Attack;
            if (a.Cut == Cut.Sweep) _sdAutoDefence = new DuelPose { Jump = true, Lift = 0.3f };
            else if (a.Power) _sdAutoDefence = Duel.Escape(a, 0.3f, _autoRng.Next(6));
            else if (a.Cut is Cut.Chop) _sdAutoDefence = new DuelPose { Shield = Guard.High };
            else _sdAutoDefence = new DuelPose { Shield = Guard.Front };
            _sdAutoFrom = _sd.Time + Math.Max(0.05, e.ActLength - 0.45);
            _sdAutoUntil = _sd.Time + e.ActLength + _sdLevel.StrikeTime + 0.3;
        }

        // ------------------------------------------------------------------ what happened

        int _sdLastCall = -1;

        void ShowdownHandle(ShowdownEvent e)
        {
            ShowdownEvents?.Invoke(e);
            if (Autoplay) ShowdownAutoDefend(e);
            var enemy = e.Enemy >= 0 ? _sd.Find(e.Enemy) : null;
            var view = enemy != null && _enemyViews.TryGetValue(enemy.Id, out var v) ? v : null;
            var hero = _views[0];
            switch (e.Kind)
            {
                case ShowdownEventKind.WaveStart:
                    if (e.Wave > 0 || _sd.Time > 0.1)
                    {
                        Call(e.Wave >= _sdLevel.Waves.Length - 1 ? ShowdownStrings.LastWave : ShowdownStrings.Wave(e.Wave + 1), null, Sun, 1.4f, 110, swords: true);
                        GameAudio.Sfx("sword_horn", 0.55f, 1.1f);
                    }
                    else
                    {
                        Call(ShowdownStrings.Wave(1), null, Sun, 1.3f, 110, 1.9f, swords: true);
                        GameAudio.Sfx("sword_horn", 0.8f);
                    }
                    break;
                case ShowdownEventKind.Arrive:
                    break;   // the leap's splash: when the view rises out of the water (ShowdownViews)
                case ShowdownEventKind.StepUp:
                    if (enemy != null && enemy.Kind == EnemyKind.Tall && _sdLevel.TallSweeps && !_sdTipSweep && Difficulty != SwordDifficulty.Hard)
                    {
                        _sdTipSweep = true;
                        Tip(ShowdownStrings.SweepTip);
                    }
                    break;
                case ShowdownEventKind.WindUp:
                    if (SwordCampaign.IsPower(e.Cut))
                    {
                        Call(SwordStrings.Special(e.Cut), null, Coral, 0.9f, 90, 0.25f, tint: new Color(1f, 0.5f, 0.4f));
                        GameAudio.Sfx(e.Cut == Cut.Fire ? "box_fire" : "box_power", 0.6f, 0.8f);
                    }
                    else if (Difficulty == SwordDifficulty.Easy) GameAudio.Sfx("sword_alert", 0.35f, 1.1f);
                    if (enemy != null && enemy.Place == EnemyPlace.Stepping && !_sdTipCharge && Difficulty != SwordDifficulty.Hard)
                    {
                        _sdTipCharge = true;
                        Tip(ShowdownStrings.ChargeTip);
                    }
                    break;
                case ShowdownEventKind.Strike:
                    GameAudio.Sfx("sword_swish", 0.55f, 0.85f + Random.Range(-0.06f, 0.06f));
                    break;
                case ShowdownEventKind.Swung:
                    GameAudio.Sfx("sword_swish", 0.4f, 1.1f + Random.Range(-0.1f, 0.1f));
                    break;
                case ShowdownEventKind.Cut:
                    CutLanded(e, enemy, view);
                    break;
                case ShowdownEventKind.KnockedOut:
                {
                    if (view != null)
                    {
                        var at = view.ChestPosition;
                        _fx.Hit(at, true, Sun, enemy.Boss ? "bam" : "zing", enemy.Boss ? 1.4f : 1f);
                        view.Hurt(e.Side, 1f);
                        if (enemy.Boss)
                        {
                            _fx.Shockwave(at, Sun);
                            _shake = Mathf.Max(_shake, 0.5f);
                            SlowMotion(0.4f, 1.0f);
                        }
                    }
                    GameAudio.Sfx(enemy != null && enemy.Boss ? "sword_hit_big" : "sword_hit", 0.85f, 1f + Random.Range(-0.06f, 0.06f));
                    world.CheerCrowd(enemy != null && enemy.Boss ? 1f : 0.35f);
                    break;
                }
                case ShowdownEventKind.Attacked:
                    Attacked(e, enemy, view);
                    break;
                case ShowdownEventKind.Clash:
                    if (view != null) _fx.Clang((hero.SwordMiddle + view.SwordMiddle) * 0.5f);
                    GameAudio.Sfx("sword_clang", 0.95f, 1f + Random.Range(-0.08f, 0.08f));
                    hero.Blocked();
                    view?.Blocked();
                    _shake = Mathf.Max(_shake, 0.18f);
                    HitStop(0.07f);
                    break;
                case ShowdownEventKind.Recoil:
                    hero.Recoil();
                    GameAudio.Sfx("sword_bounce", 0.7f, 1.05f + Random.Range(-0.05f, 0.05f));
                    if (!_sdTipBounce && Difficulty != SwordDifficulty.Hard)
                    {
                        _sdTipBounce = true;
                        Tip(ShowdownStrings.BouncedTip);
                    }
                    break;
                case ShowdownEventKind.HeartGained:
                    GameAudio.Sfx("sword_heart", 0.8f);
                    PopupAt(hero.HeadPosition + Vector3.up * 0.5f + Vector3.forward * 0.6f, ShowdownStrings.HeartBack, Coral);
                    break;
                case ShowdownEventKind.Combo:
                    Call(ShowdownStrings.InRow(e.Combo), null, Sun, 1.1f, e.Combo >= 10 ? 100 : 84, gold: true);
                    GameAudio.Sfx("sword_combo", 0.6f, 1f + Mathf.Min(0.2f, e.Combo * 0.005f));
                    world.CheerCrowd(0.5f);
                    break;
                case ShowdownEventKind.BreatherStart:
                    Call(ShowdownStrings.Balloons, null, Sky, 2.2f, 70);
                    world.CheerCrowd(0.6f);
                    break;
                case ShowdownEventKind.BalloonUp:
                    GameAudio.Sfx("whoosh", 0.25f, 1.5f);
                    break;
                case ShowdownEventKind.BalloonPopped:
                    PopBalloon(e.Enemy);
                    break;
                case ShowdownEventKind.BossIn:
                {
                    var boss = _sdLevel.Boss;
                    Call(boss.Name.ToUpperInvariant(), ShowdownStrings.TheChampion, Coral, 2.4f, 120, 0.4f, gold: true);
                    GameAudio.Sfx("sword_horn", 0.9f, 0.85f);
                    _portraits.Forget(1);
                    world.CheerCrowd(1f);
                    break;
                }
                case ShowdownEventKind.PowerFull:
                    GameAudio.Sfx("box_power", 0.8f);
                    Call(SwordStrings.PowerFull, null, Sun, 1.8f, 70, 0.4f, tint: Sun);
                    break;
                case ShowdownEventKind.SuperStart:
                    GameAudio.Sfx("box_super", 1f);
                    Call(SwordStrings.Super, null, Sun, 1.3f, 140, gold: true);
                    break;
                case ShowdownEventKind.SuperHit:
                    GameAudio.Sfx("sword_hit", 1f, 0.8f);
                    _fx.Shockwave(hero.SwordTip, Sun, 3f);
                    _shake = 0.8f;
                    _superFlash = 1f;
                    HitStop(0.16f);
                    world.CheerCrowd(1f);
                    break;
                case ShowdownEventKind.Won:
                    GameAudio.StopMusic(0.6f);
                    Call(ShowdownStrings.Cleared, SwordStrings.Stage(_sdLevel.Stage), Sun, 3.2f, 130, 0.8f, gold: true);
                    break;
                case ShowdownEventKind.Lost:
                    GameAudio.StopMusic(0.6f);
                    Call(SwordStrings.YouLost, null, Coral, 3.2f, 130, 0.3f, tint: new Color(1f, 0.5f, 0.45f));
                    break;
            }
        }

        /// <summary>The hero's cut arrived at the enemy in front.</summary>
        void CutLanded(ShowdownEvent e, Enemy enemy, FighterView view)
        {
            if (view == null) return;
            var at = view.ChestPosition + Vector3.up * 0.15f;
            switch (e.Outcome)
            {
                case Outcome.Hit:
                case Outcome.Interrupted:
                case Outcome.Broken:
                {
                    bool hard = e.Class == HitClass.Big;
                    bool big = hard || e.Counter || e.Outcome == Outcome.Broken;
                    bool light = e.Class == HitClass.Small && !big;
                    bool down = enemy != null && enemy.Life <= 0;
                    if (!down)
                    {
                        if (hard) GameAudio.Sfx("sword_hit_big", 0.8f, 1f + Random.Range(-0.05f, 0.05f));
                        else GameAudio.Sfx(big ? "sword_hit" : "sword_hurt", big ? 0.95f : light ? 0.6f : 0.8f, (light ? 1.12f : 1f) + Random.Range(-0.08f, 0.08f));
                        _fx.Hit(at, big, big ? Sun : Color.white, big ? (e.Outcome == Outcome.Broken ? "bam" : "zing") : "", big ? 1.1f : 0.8f);
                        view.Hurt(e.Side, big ? 1f : 0.65f);
                    }
                    if (e.Counter) PopupAt(at + Vector3.up * 0.6f, SwordStrings.Counter, Sun);
                    else if (e.Outcome == Outcome.Broken) PopupAt(at + Vector3.up * 0.6f, SwordStrings.CoverBroken, Sun);
                    else if (!down && enemy != null && enemy.Act == Act.WindUp)
                    {
                        // an armoured one: cut, but its blade still comes
                        PopupAt(at + Vector3.up * 0.6f, ShowdownStrings.Armoured, Coral);
                        if (!_sdTipArmour && Difficulty != SwordDifficulty.Hard) { _sdTipArmour = true; Tip(ShowdownStrings.Armoured); }
                    }
                    HitStop(hard ? 0.11f : big ? 0.09f : light ? 0.035f : 0.05f);
                    if (big) _fx.Shockwave(at, Sun);
                    _shake = Mathf.Max(_shake, hard ? 0.3f : big ? 0.22f : light ? 0.06f : 0.1f);
                    _kick = Mathf.Max(_kick, big ? 1f : light ? 0.3f : 0.5f);
                    break;
                }
                case Outcome.Blocked:
                {
                    var shield = view.ShieldCentre;
                    GameAudio.Sfx("sword_block", 0.75f, 1f + Random.Range(-0.08f, 0.08f));
                    _fx.Clang(shield);
                    _fx.Block(shield);
                    view.Blocked();
                    HitStop(0.04f);
                    PopupAt(shield + Vector3.up * 0.35f, ShowdownStrings.Bounced, Coral);
                    _shake = Mathf.Max(_shake, 0.1f);
                    break;
                }
            }
        }

        /// <summary>An enemy's cut arrived at the hero.</summary>
        void Attacked(ShowdownEvent e, Enemy enemy, FighterView view)
        {
            var hero = _views[0];
            switch (e.Outcome)
            {
                case Outcome.Blocked:
                {
                    var shield = hero.ShieldCentre;
                    GameAudio.Sfx("sword_block", 0.75f, 1f + Random.Range(-0.08f, 0.08f));
                    _fx.Clang(shield, burst: true);
                    _fx.Block(shield);
                    hero.Blocked();
                    view?.Recoil();
                    GameAudio.Sfx("sword_bounce", 0.55f, 0.92f);
                    HitStop(0.04f);
                    PopupAt(shield + Vector3.up * 0.35f, SwordStrings.Blocked, Sky);
                    break;
                }
                case Outcome.Dodged:
                    GameAudio.Sfx("whoosh", 0.8f, 1.0f);
                    _fx.Whoosh(hero.HeadPosition);
                    PopupAt(hero.HeadPosition + Vector3.up * 0.35f, SwordStrings.Dodged, Leaf);
                    SlowMotion(0.4f, 0.55f);
                    _dodgeFlash = 1f;
                    break;
                case Outcome.Hit:
                {
                    bool big = e.Class == HitClass.Big;
                    GameAudio.Sfx(big ? "sword_hit_big" : "sword_hit", 0.8f, 0.9f + Random.Range(-0.05f, 0.05f));
                    _fx.Hit(hero.ChestPosition + Vector3.up * 0.15f, true, Coral, "bam", big ? 1.3f : 1f);
                    hero.Hurt(-e.Side, 1f);
                    _hurtFlash = big ? 0.7f : 0.5f;
                    _shake = Mathf.Max(_shake, big ? 0.6f : 0.4f);
                    HitStop(0.08f);
                    break;
                }
                default:
                    GameAudio.Sfx("sword_swish", 0.5f, 0.9f);
                    break;
            }
        }

        // ------------------------------------------------------------------ the enemies on the screen

        readonly Dictionary<int, FighterView> _enemyViews = new Dictionary<int, FighterView>();
        readonly Dictionary<string, List<FighterView>> _enemyPool = new Dictionary<string, List<FighterView>>();
        readonly Dictionary<int, string> _enemyKeys = new Dictionary<int, string>();
        readonly HashSet<int> _enemySplashed = new HashSet<int>();
        readonly Queue<(string key, Func<FighterView> make)> _lookQueue = new Queue<(string, Func<FighterView>)>();
        FighterView _bossView;

        /// <summary>The stage's looks built one a frame through its first wave's call (a new look's chibi merges in ~25 ms
        /// on the box: built all at once they stalled a frame), one view of each kept for later.</summary>
        void PrepareLooks(int stage)
        {
            _lookQueue.Clear();
            var kinds = new HashSet<EnemyKind>();
            foreach (var wave in ShowdownLevel.Paths[stage]) foreach (var k in wave) kinds.Add(k);
            foreach (var k in kinds)
                for (int v = 0; v < ShowdownLooks.Variants(k); v++)
                {
                    var look = ShowdownLooks.For(world.Place, k, v);
                    _lookQueue.Enqueue((look.Key, () => MakeEnemyView(look)));
                }
            _lookQueue.Enqueue(("boss", () => MakeBossView()));
        }

        void BuildALook()
        {
            if (_lookQueue.Count == 0) return;
            var (key, make) = _lookQueue.Dequeue();
            if (key == "boss")
            {
                if (_bossView == null) _bossView = make();
                return;
            }
            if (_enemyPool.TryGetValue(key, out var list) && list.Count > 0) return;
            Release(key, make());
        }

        FighterView MakeEnemyView(ShowdownLooks.Enemy look)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var v = FighterView.Create(look.Key, world.transform, look.Look, look.Scale, false, 1, art.KitMesh(look.Sword.Mesh), look.Sword.Colours,
                                       look.Shield.None ? null : art.KitMesh(look.Shield.Mesh), look.Shield.Colours, art.athlete, null, art.cape);
            v.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Debug.Log($"[Sword] Showdown {look.Key} built in {watch.ElapsedMilliseconds} ms");
            return v;
        }

        FighterView MakeBossView()
        {
            var o = _sdLevel.Boss;
            var look = SwordLooks.Opponent(o.Id);
            var v = FighterView.Create(o.Name, world.transform, look.Look, o.Scale, false, 1, art.KitMesh(look.Sword.Mesh), look.Sword.Colours,
                                       look.Shield.None ? null : art.KitMesh(look.Shield.Mesh), look.Shield.Colours, art.athlete, look.Cape, art.cape);
            v.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            v.gameObject.SetActive(false);
            return v;
        }

        void Release(string key, FighterView v)
        {
            if (v == null) return;
            v.gameObject.SetActive(false);
            if (!_enemyPool.TryGetValue(key, out var list)) _enemyPool[key] = list = new List<FighterView>();
            list.Add(v);
        }

        FighterView ViewOf(Enemy e)
        {
            if (_enemyViews.TryGetValue(e.Id, out var v)) return v;
            if (e.Boss)
            {
                if (_bossView == null) _bossView = MakeBossView();
                v = _bossView;
            }
            else
            {
                var look = ShowdownLooks.For(world.Place, e.Kind, e.Look);
                if (_enemyPool.TryGetValue(look.Key, out var list) && list.Count > 0)
                {
                    v = list[list.Count - 1];
                    list.RemoveAt(list.Count - 1);
                }
                else v = MakeEnemyView(look);
                _enemyKeys[e.Id] = look.Key;
            }
            v.gameObject.SetActive(true);
            _enemyViews[e.Id] = v;
            return v;
        }

        /// <summary>Every enemy view gone (a new stage, back to the map): the pool's too (the place may change).</summary>
        void ClearEnemies()
        {
            foreach (var v in _enemyViews.Values) if (v != null && v != _bossView) Destroy(v.gameObject);
            foreach (var list in _enemyPool.Values) foreach (var v in list) if (v != null) Destroy(v.gameObject);
            if (_bossView != null) Destroy(_bossView.gameObject);
            _bossView = null;
            _enemyViews.Clear();
            _enemyPool.Clear();
            _enemyKeys.Clear();
            _enemySplashed.Clear();
            _lookQueue.Clear();
            foreach (var b in _balloons.Values) if (b != null) Destroy(b);
            _balloons.Clear();
        }

        /// <summary>The hero and every enemy where the rules put them, posed from what they do.</summary>
        void ShowdownViews(float dt)
        {
            var hero = _views[0];
            if (hero != null)
            {
                hero.transform.localPosition = new Vector3(0f, SwordWorld.PlatformY, ShowdownLevel.HeroZ);
                hero.transform.localRotation = Quaternion.identity;
                hero.FollowPlayer(_sd.HeroAct, _sd.HeroActTime, _sd.HeroActLength, _sd.Power, false, false, LiveOf(0), dt);
            }
            bool clouds = world.Place == 3;
            float water = clouds ? -4.2f : 0f;
            foreach (var e in _sd.Enemies)
            {
                if (e.Place == EnemyPlace.Offstage || e.Place == EnemyPlace.Arriving && e.PlaceTime < 0f) continue;
                if (e.Place == EnemyPlace.Gone)
                {
                    if (_enemyViews.TryGetValue(e.Id, out var gone))
                    {
                        _enemyViews.Remove(e.Id);
                        if (e.Boss) gone.gameObject.SetActive(false);
                        else Release(_enemyKeys.TryGetValue(e.Id, out var key) ? key : "", gone);
                    }
                    continue;
                }
                var v = ViewOf(e);
                var pos = new Vector3(0f, SwordWorld.PlatformY, e.Z);
                var rot = Quaternion.Euler(0f, 180f, 0f);
                var act = e.Act;
                switch (e.Place)
                {
                    case EnemyPlace.Arriving:
                    {
                        // a leap up out of the water (above the clouds: out of a cloud) onto the walkway's far end
                        float u = Mathf.Clamp01(e.PlaceTime / ShowdownLevel.ArriveSeconds);
                        float from = water - 1.0f - SwordWorld.PlatformY;
                        pos.y = SwordWorld.PlatformY + Mathf.Lerp(from, 0f, u) + 2.2f * u * (1f - u) * 1.4f;
                        pos.z = Mathf.Lerp(Showdown.FarZ + 0.5f, e.Z, u);
                        pos.x = Mathf.Lerp(e.Id % 2 == 0 ? -0.4f : 0.4f, QueueX(e), u);
                        if (!_enemySplashed.Contains(e.Id) && pos.y > water - 0.4f)
                        {
                            _enemySplashed.Add(e.Id);
                            var at = new Vector3(pos.x, water, pos.z);
                            _fx.Splash(at, clouds, 0.3f, word: false);
                            if (!clouds) world.Splash(at, 0.6f);
                            GameAudio.Sfx(clouds ? "sword_poof" : "sword_leap", clouds ? 0.35f : 0.6f, 1f + Random.Range(-0.08f, 0.08f));
                        }
                        act = Act.Ready;
                        break;
                    }
                    case EnemyPlace.Queued:
                        pos.x = QueueX(e);
                        break;
                    case EnemyPlace.Stepping:
                    {
                        float u = Mathf.Clamp01(e.PlaceTime / ShowdownLevel.StepSeconds);
                        pos.x = Mathf.Lerp(QueueX(e), 0f, u * u * (3f - 2f * u));
                        break;
                    }
                    case EnemyPlace.Falling:
                    {
                        // knocked off the walkway: up a little, back away from the hero and out to the side, tumbling
                        // backward, the splash, gone
                        float t = e.PlaceTime;
                        int s = e.FallSide == 0 ? 1 : e.FallSide;
                        pos.x = s * Mathf.Min(1.4f, t * 1.7f);
                        pos.z = e.Z + Mathf.Min(1.3f, t * 1.8f);
                        pos.y = SwordWorld.PlatformY + 1.8f * t - 4.9f * t * t;
                        if (pos.y < water - 1.6f) pos.y = water - 1.6f;
                        rot = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(-Mathf.Min(80f, t * 260f), 0f, s * Mathf.Min(40f, t * 140f));
                        if (_enemySplashed.Contains(e.Id) && pos.y < water + 0.1f)
                        {
                            _enemySplashed.Remove(e.Id);
                            var at = new Vector3(pos.x, water, pos.z);
                            _fx.Splash(at, clouds, e.Boss ? 1f : 0.55f, word: e.Boss);
                            if (!clouds) world.Splash(at, e.Boss ? 1.4f : 0.9f);
                            GameAudio.Sfx(clouds ? "sword_poof" : "sword_splash", e.Boss ? 1f : 0.6f, e.Boss ? 0.9f : 1.15f + Random.Range(-0.08f, 0.08f));
                        }
                        act = Act.Falling;
                        break;
                    }
                }
                v.transform.localPosition = pos;
                v.transform.localRotation = rot;
                // the waiting ones in low detail (the box: a chibi's cost is its pixels), the one in front and the boss full
                if (v.Chibi != null && !e.Boss) v.Chibi.Low = e.Place != EnemyPlace.Engaged && e.Place != EnemyPlace.Stepping;
                bool front = e.Place is EnemyPlace.Engaged or EnemyPlace.Stepping;
                var guard = e.HasShield && (front || e.Place == EnemyPlace.Queued) ? e.Guard : Guard.Open;
                if (!front && act != Act.Falling) act = _sd.Phase == ShowdownPhase.Over ? e.Act : Act.Ready;
                v.FollowState(act, e.ActTime, e.ActLength, e.Attack, guard, _sdLevel.StrikeTime, false, false, dt);
                if (e.Boss && v.Posed) _portraits.Ensure(1, v);
            }
            UpdateBalloons(dt);
        }

        /// <summary>A waiting enemy's place across the walkway: a loose line, every other one a little to a side.</summary>
        static float QueueX(Enemy e) => e.Slot % 2 == 0 ? -0.24f : 0.24f;

        // ------------------------------------------------------------------ the balloons

        readonly Dictionary<int, GameObject> _balloons = new Dictionary<int, GameObject>();
        static readonly Color[] BalloonColours =
        {
            new Color(1f, 0.35f, 0.31f), new Color(0.19f, 0.78f, 0.96f), new Color(1f, 0.79f, 0.24f), new Color(0.48f, 0.38f, 1f),
        };
        MaterialPropertyBlock _balloonBlock;

        void UpdateBalloons(float dt)
        {
            foreach (var b in _sd.Balloons)
            {
                if (b.Popped) continue;
                if (!_balloons.TryGetValue(b.Id, out var go)) _balloons[b.Id] = go = MakeBalloon(b);
                go.transform.localPosition = new Vector3(b.X, SwordWorld.PlatformY + b.Height + 0.35f, ShowdownLevel.HeroZ + 1.15f);
                go.transform.localRotation = Quaternion.Euler(6f * Mathf.Sin(b.Age * 2.1f + b.Id), 0f, 8f * Mathf.Sin(b.Age * 1.7f + b.Id));
            }
            // the breather over: the ones left drift away
            var gone = new List<int>();
            foreach (var kv in _balloons)
            {
                bool still = false;
                foreach (var b in _sd.Balloons) if (b.Id == kv.Key && !b.Popped) still = true;
                if (!still) gone.Add(kv.Key);
            }
            foreach (int id in gone)
            {
                if (_balloons[id] != null) Destroy(_balloons[id]);
                _balloons.Remove(id);
            }
        }

        /// <summary>A balloon: a glossy egg-shaped sphere in a brand colour with its knot (the kit's material, its first colour
        /// region set per balloon).</summary>
        GameObject MakeBalloon(Balloon b)
        {
            var go = new GameObject($"Balloon {b.Id}");
            go.transform.SetParent(world.transform, false);
            var colour = BalloonColours[b.Colour % BalloonColours.Length];
            _balloonBlock ??= new MaterialPropertyBlock();
            var regions = new Vector4[24];
            var l = colour.linear;
            for (int i = 0; i < regions.Length; i++) regions[i] = new Vector4(l.r, l.g, l.b, 0.75f);
            void Part(Vector3 at, Vector3 size)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(go.transform, false);
                p.transform.localPosition = at;
                p.transform.localScale = size;
                var r = p.GetComponent<MeshRenderer>();
                r.sharedMaterial = art.athlete;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                _balloonBlock.SetVectorArray("_Regions", regions);
                r.SetPropertyBlock(_balloonBlock);
            }
            Part(Vector3.zero, new Vector3(0.34f, 0.4f, 0.34f));
            Part(new Vector3(0f, -0.21f, 0f), new Vector3(0.06f, 0.05f, 0.06f));
            return go;
        }

        void PopBalloon(int id)
        {
            if (_balloons.TryGetValue(id, out var go) && go != null)
            {
                var at = go.transform.position;
                _fx.Confetti(at, 40);
                _fx.Pop(at, "bam", 0.7f);
                Destroy(go);
            }
            _balloons.Remove(id);
            GameAudio.Sfx("arcade_pop", 0.8f, 1f + Random.Range(-0.1f, 0.1f));
        }

        // ------------------------------------------------------------------ the camera and the glows

        /// <summary>Showdown's shots: the walkway from high behind as the stage starts, the duel's view behind the
        /// see-through hero, the champion close up as it lands, the super from the side, the hero from the front at the end.</summary>
        void ShowdownCamera(float dt)
        {
            var feet = new Vector3(0f, SwordWorld.PlatformY, ShowdownLevel.HeroZ);
            Shot shot;
            Vector3 pos, look;
            float fov;
            bool over = _sdStage == SdStage.Result || _sd != null && _sd.Phase == ShowdownPhase.Over && Time.time - _sdOverAt > 0.9f && _sdOverAt > 0f;
            if (_sd == null || over)
            {
                shot = Shot.Winner;
                var at = feet + new Vector3(0f, 0.65f, 0f);
                pos = at + new Vector3(1.4f, 1.4f, 2.55f);
                var right = Vector3.Cross(Vector3.up, (at - pos).normalized).normalized;
                look = at + right * 0.42f;
                fov = 40f;
            }
            else if (_sd.Phase == ShowdownPhase.Starting && _sd.Wave == 0 && _sd.PhaseTime < 1.7f)
            {
                shot = Shot.IntroPlace;
                pos = feet + new Vector3(2.4f, 3.3f, -4.2f);
                look = feet + new Vector3(0f, 0.5f, 3.4f);
                fov = 42f;
            }
            else if (_sd.Phase == ShowdownPhase.BossIn && _sd.PhaseTime > 0.5f && _sd.PhaseTime < 2.3f && _bossView != null && _bossView.gameObject.activeSelf)
            {
                shot = Shot.IntroFoe;
                var head = _bossView.HeadPosition;
                pos = head + new Vector3(-1.7f, 0.1f, -2.4f) * _bossView.Size;
                look = head + new Vector3(0f, -0.28f, 0f);
                fov = 34f;
            }
            else if (_sd.HeroAct == Act.Super)
            {
                shot = Shot.Super;
                pos = feet + new Vector3(3.0f, 1.7f, 1.0f);
                look = feet + new Vector3(0f, 0.9f, 1.4f);
                fov = 46f;
            }
            else
            {
                shot = Shot.Duel;
                pos = feet + DuelCamera;
                look = feet + DuelLook;
                fov = DuelFov + 1.5f * _kick;
                _kick = Mathf.MoveTowards(_kick, 0f, dt * 6f);
            }
            Ghost(shot is Shot.Duel or Shot.IntroPlace);
            Aim(cam, ref _camPos, ref _camRot, pos, look, fov, shot, dt, true);
            _camStarted = true;
        }

        /// <summary>Each frame: the swords' trails (the hero's, the enemy in front's), a power cut's tell, the glint ending
        /// every wind-up, the super's gold.</summary>
        void ShowdownGlows()
        {
            if (_sd == null) return;
            var hero = _views[0];
            if (hero != null)
            {
                var c = _sd.HeroAct == Act.Super ? new Color(1f, 0.85f, 0.3f, 0.9f) : new Color(0.75f, 0.92f, 1f, 0.75f);
                _fx.SwordTrail(0, hero.SwordTip, hero.SwordMiddle, hero.Cutting, c, Time.unscaledDeltaTime);
                if (_sd.Power >= 1f) _fx.Glow(hero.SwordMiddle, 0.5f + 0.08f * Mathf.Sin(Time.time * 9f), new Color(1f, 0.85f, 0.3f, 0.55f));
                if (_sd.HeroAct == Act.Super)
                {
                    _fx.Glow(hero.SwordTip, 1.0f, new Color(1f, 0.85f, 0.35f, 0.9f));
                    _fx.Glow(hero.ChestPosition, 1.6f, new Color(1f, 0.7f, 0.3f, 0.35f));
                }
            }
            var e = _sd.Engaged;
            if (e == null || !_enemyViews.TryGetValue(e.Id, out var v)) return;
            bool power = e.Attack.Power;
            _fx.SwordTrail(1, v.SwordTip, v.SwordMiddle, v.Cutting, power ? new Color(1f, 0.45f, 0.25f, 0.85f) : new Color(1f, 0.92f, 0.8f, 0.7f), Time.unscaledDeltaTime);
            if (e.Act == Act.WindUp)
            {
                float k = Mathf.Clamp01(e.ActTime / Mathf.Max(0.05f, e.ActLength));
                if (power)
                {
                    var c = e.Attack.Cut switch
                    {
                        Cut.Fire => new Color(1f, 0.55f, 0.15f, 0.85f),
                        Cut.Spin => new Color(0.75f, 0.5f, 1f, 0.8f),
                        Cut.Lunge => new Color(1f, 0.95f, 0.6f, 0.8f),
                        _ => new Color(1f, 0.35f, 0.3f, 0.8f),
                    };
                    _fx.Glow(v.SwordMiddle, 0.4f + 0.55f * k + 0.05f * Mathf.Sin(Time.time * 30f), c);
                    _fx.Glow(v.SwordTip, 0.25f + 0.3f * k, c);
                }
                else
                {
                    // the tell's end: a glint on the blade (the moment to answer), earlier and longer on Easy
                    float peak = Difficulty == SwordDifficulty.Easy ? 0.5f : 0.68f;
                    float g = Mathf.Clamp01(1f - Mathf.Abs(k - (peak + 0.16f)) / 0.2f);
                    if (k > peak && g > 0f)
                    {
                        _fx.Glow(v.SwordTip, 0.22f + 0.38f * g, new Color(1f, 1f, 0.92f, 0.95f * g));
                        _fx.Glow(v.SwordTip, 0.9f * g, new Color(1f, 0.95f, 0.7f, 0.35f * g));
                    }
                }
            }
            if (e.Act == Act.Dizzy) _fx.DizzyStars(v.HeadPosition, Time.time);
        }
    }
}
