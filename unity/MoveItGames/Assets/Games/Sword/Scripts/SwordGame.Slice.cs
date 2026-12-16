using System;
using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace MoveIt.Games.Sword
{
    /// <summary>
    /// Speed Slice (2026-12-08, after Wii Sports Resort's: docs/wii-sword.md "Speed Slice"), chosen on the map's first row:
    /// the two knights face each other across a wooden stand in the middle of the platform; a thing drops onto it (a
    /// watermelon, a loaf, an egg...), a moment later an arrow shows the way to cut it, and whoever cuts that way first
    /// scores (<see cref="SpeedSlice"/>: judged at the moment the camera saw each cut; a cut the wrong way or before the arrow
    /// bounces off and stuns its cutter for a moment, a countdown over its head). First to ten. Against the climb's twelve
    /// knights one after another (<see cref="SliceProgress"/>: its own ladder per difficulty), or two players side by side
    /// (the screen split, each over their own knight's shoulder). What it looks like is <see cref="SliceView"/>; the HUD
    /// SwordGame.SliceHud.cs. The duel, its climb and its rewards are untouched.
    /// Keys without a camera: ← → ↓ cut that way, Z ↙, X ↘; the remote's ← → ↓ too. PerfLab <c>game=slice</c> (with
    /// <c>autoplay=1</c>: the hero cuts by itself like a good player, match after match, nothing saved).
    /// </summary>
    public sealed partial class SwordGame
    {
        const string SliceKey = "sword.slice";
        /// <summary>Where the knights stand in Speed Slice (m from the stand): the hero a little left of the camera's line,
        /// the rival off to the right, both turned to the stand, so the thing on it stands against the planks and the
        /// water rather than in front of the rival's body.</summary>
        public static readonly Vector3 SliceHeroAt = new Vector3(-0.2f, 0f, -0.85f), SliceRivalAt = new Vector3(0.45f, 0f, 0.9f);

        enum SliceStage { None, Play, Result }

        SliceProgress _slice = new SliceProgress();
        SpeedSlice _match;
        SliceView _sliceView;
        SliceStage _sliceStage;
        float _sliceOverAt = -1f, _arrowShownAt = -10f, _pointAt = -10f;
        int _lastScorer = -1;
        float _lastReaction;
        SliceReward _sliceReward;
        int _sliceRival;
        readonly float[] _scoredAt = { -10f, -10f };

        /// <summary>The match on (or just played; tests and logs).</summary>
        public SpeedSlice SliceMatch => _match;
        public SliceProgress SliceLadder => _slice;
        public SliceReward LastSliceReward => _sliceReward;
        /// <summary>Speed Slice's results showing.</summary>
        public bool SliceResults => _sliceStage == SliceStage.Result;
        /// <summary>Every event of a match (tests and logs).</summary>
        public event Action<SliceEvent> SliceEvents;
        /// <summary>A player's cut the camera saw during a match: the player, its match time, its way (tests).</summary>
        public event Action<int, double, SliceWay> SliceCutSeen;
        /// <summary>The rival chosen on the map at this difficulty.</summary>
        int SliceRival => Mathf.Clamp(_slice.Selected[_progress.Difficulty], 0, SliceProgress.Rivals - 1);

        // ------------------------------------------------------------------ the map's hooks (SwordGame.Modes.cs)

        partial void SliceStart()
        {
            _slice = SliceProgress.Load(PlayerPrefs.GetString(SliceKey, ""));
            if (PerfSwitches.Get("game") == "slice")
            {
                // measuring on the box: diff=0-2 and rival=0-11 (that rival, opened), mode=versus; nothing saved
                _progress.Game = 1;
                _measuring = true;
                if (PerfSwitches.Get("mode") == "versus") _slice.Players = 1;
                if (int.TryParse(PerfSwitches.Get("diff"), out int d)) _progress.Difficulty = Mathf.Clamp(d, 0, SliceProgress.Difficulties - 1);
                if (int.TryParse(PerfSwitches.Get("rival"), out int r))
                {
                    r = Mathf.Clamp(r, 0, SliceProgress.Rivals - 1);
                    _slice.Beaten[_progress.Difficulty] = Mathf.Max(_slice.Beaten[_progress.Difficulty], r);
                    _slice.Selected[_progress.Difficulty] = r;
                }
            }
        }

        void SaveSlice()
        {
            if (!Saving || _measuring) return;
            PlayerPrefs.SetString(SliceKey, _slice.Save());
            PlayerPrefs.Save();
        }

        partial void SliceMapMode(ref int mode) => mode = _slice.Players;

        partial void SliceRows(List<Row> rows)
        {
            rows.Add(Row.Players);
            rows.Add(Row.Duel);
        }

        partial void SliceMapFoe(ref OpponentProfile foe) => foe = SwordCampaign.Opponent(Current == Phase.Slice ? _sliceRival : SliceRival);

        partial void SliceMenu(Row row, int step, ref bool handled)
        {
            switch (row)
            {
                case Row.Players:
                    _slice.Players = 1 - _slice.Players;
                    _readySince = -1f;
                    _slots.ClearReady();
                    if (!Rows().Contains(_row)) _row = Row.Players;
                    break;
                case Row.Duel when _slice.Players == 1:
                {
                    // two players: the place (any opened at any difficulty), as for the duel
                    int s = _progress.VersusStage;
                    for (int k = 0; k < SwordCampaign.Stages.Length; k++)
                    {
                        s = (s + step + SwordCampaign.Stages.Length) % SwordCampaign.Stages.Length;
                        if (_progress.StageOpen(s)) break;
                    }
                    _progress.VersusStage = s;
                    Save();
                    break;
                }
                case Row.Duel:
                {
                    int next = Mathf.Clamp(SliceRival + step, 0, SliceProgress.Rivals - 1);
                    if (!_slice.Unlocked(Difficulty, next))
                    {
                        GameAudio.Sfx("ui_back", 0.5f);
                        handled = true;
                        return;
                    }
                    _slice.Selected[_progress.Difficulty] = next;
                    break;
                }
                default:
                    return;
            }
            ShowDuel(false);
            GameAudio.Sfx("ui_select", 0.5f);
            SaveSlice();
            handled = true;
        }

        partial void SliceBegin(bool alone)
        {
            if (alone) _slice.Players = 0;
            BeginSlice(alone ? 0 : _slice.Players);
        }

        /// <summary>Test hook and the map's start: a match against the chosen rival (<paramref name="players"/> 0) or between
        /// two players (1).</summary>
        public void BeginSlice(int players)
        {
            _progress.Game = 1;
            _slice.Players = players;
            _mode = players;
            _sliceRival = SliceRival;
            ShowDuel(false);
            var level = _mode == 1 ? SliceLevel.ForVersus(Difficulty) : SliceLevel.For(Difficulty, _sliceRival);
            _match = new SpeedSlice(level, Environment.TickCount);
            if (_sliceView == null) _sliceView = SliceView.Create(world, art.place, _fx);
            _sliceView.Show(true);
            _sliceView.Clear();
            foreach (var p in _players) p.Moves.Recenter();
            _slots.Recenter();
            _calls.Clear();
            _popups.Clear();
            _sliceStage = SliceStage.Play;
            _sliceOverAt = -1f;
            _sliceReward = null;
            _lastScorer = -1;
            _scoredAt[0] = _scoredAt[1] = -10f;
            _hitStopUntil = 0f;
            _autoCutAt = double.MaxValue;
            SetPhase(Phase.Slice);
            world.ResetPlanks();
            GameAudio.PlayMusic(DuelSong(PlaceNow));
            GameAudio.Sfx("sword_horn", 0.7f);
            Call(SliceStrings.Title, SliceStrings.FirstTo(level.PointsToWin), Sun, SpeedSlice.StartDelay, 120, swords: true);
            if (_input != null && PlayerGate.State(_input) != GateState.NoService) _input.PreferBody();
            Debug.Log($"[Slice] Match at {Difficulty}, {(_mode == 1 ? "two players" : $"rival {_sliceRival + 1} ({SwordCampaign.Opponent(_sliceRival).Id})")}, " +
                      (_mode == 1 ? "" : $"rank {level.WiiRank:0}, the computer {level.CpuTime(0f):0.00} s from the arrow"));
        }

        void EndSlice()
        {
            _sliceOverAt = -1f;
            _sliceStage = SliceStage.Result;
            var me = _match.Sides[0];
            bool won = _match.Winner == 0;
            _sliceReward = _slice.Record(Difficulty, _mode == 1 ? -1 : _sliceRival, won, me.Right > 0 ? me.BestReaction : 0f);
            SaveSlice();
            if (won || _mode == 1)
            {
                GameAudio.Jingle("jingle_win", 0.3f);
                var winner = _views[Mathf.Max(0, _match.Winner)];
                if (winner != null) _fx.Confetti(winner.HeadPosition + Vector3.up * 0.3f, _sliceReward.NewRival >= 0 || _sliceReward.LadderDone ? 220 : 120);
                world.CheerCrowd(1f);
            }
            else GameAudio.Jingle("jingle_gameover", 0.2f);
            _phaseTime = 0f;
            var them = _match.Sides[1];
            Debug.Log($"[Slice] Match over: {(_mode == 1 ? $"player {_match.Winner + 1} won" : won ? "won" : "lost")} {me.Points}-{them.Points} " +
                      $"in {_match.Things} things; right {me.Right}, wrong {me.Wrong}, early {me.Early}, wind-ups {me.WindUps}, ignored {me.Ignored}, " +
                      $"mean {me.MeanReaction:0.00} s, best {(me.Right > 0 ? me.BestReaction : 0f):0.00} s; the other: right {them.Right}, wrong {them.Wrong}" +
                      (_sliceReward.NewRival >= 0 ? $"; rival {_sliceReward.NewRival + 1} opened" : "") + (_sliceReward.LadderDone ? "; the ladder done" : ""));
        }

        void LeaveSlice()
        {
            _sliceStage = SliceStage.None;
            _match = null;
            _sliceView?.Show(false);
            _mode = 0;
            ShowDuel(false);
            SetPhase(Phase.Waiting);
            GameAudio.PlayMusic("sword_map");
        }

        // ------------------------------------------------------------------ the frame

        partial void SliceFrame(float dt)
        {
            if (_match == null) return;
            if (_sliceStage == SliceStage.Result)
            {
                SliceViews(dt);
                if (_phaseTime < resultDelay) return;
                if (ReadyToGo(_mode, out bool alone) || Autoplay && _phaseTime > resultDelay + 1.5f)
                {
                    if (alone) _slice.Players = 0;
                    BeginSlice(alone ? 0 : _mode);
                }
                else if (RemoteInput.Left || RemoteInput.Right || RemoteInput.Up || RemoteInput.Down) LeaveSlice();
                return;
            }
            _paused = !Autoplay && (_mode == 0 ? !UsingKeys && PlayerGate.ShouldPause(_input) : TwoPlayersPaused());
            if (_paused)
            {
                SliceViews(dt);
                return;
            }
            if (Autoplay) SliceAutoplay();
            else if (UsingKeys) SliceKeys();
            float step = dt * (Time.unscaledTime < _hitStopUntil ? 0.03f : 1f);
            _match.Step(step);
            foreach (var e in _match.Events) SliceHandle(e);
            _match.Events.Clear();
            SliceViews(dt);
            if (_match.Phase == SlicePhase.Over && _sliceOverAt < 0f) _sliceOverAt = Time.time;
            if (_sliceOverAt > 0f && Time.time - _sliceOverAt > 2.4f) EndSlice();
        }

        /// <summary>The knights at their marks either side of the stand: in their stance, their strokes playing; a stunned one
        /// reels (its stars: SliceGlows).</summary>
        void SliceViews(float dt)
        {
            for (int i = 0; i < 2; i++)
            {
                var v = _views[i];
                if (v == null) continue;
                var at = i == 0 ? SliceHeroAt : SliceRivalAt;
                v.transform.localPosition = at + Vector3.up * SwordWorld.PlatformY;
                v.transform.localRotation = Quaternion.LookRotation(new Vector3(-at.x, 0f, -at.z));
                v.Idle(Guard.Open, dt);
            }
        }

        // ------------------------------------------------------------------ input

        /// <summary>A camera sample's cuts (SwordGame.ReadBody read them with <see cref="DuelMoves"/>): each goes to the match
        /// at the match time the camera saw it (the sample's age taken off now), then how far the camera has told
        /// everything.</summary>
        partial void SliceCuts(Body body, List<SwordCut> cuts)
        {
            int k = _players[0].Body == body ? 0 : _players[1].Body == body ? 1 : -1;
            if (k < 0 || (_mode == 0 && k > 0)) return;
            foreach (var c in cuts)
                Debug.Log($"[Slice] Player {k + 1} cut {SpeedSlice.WayOf(c.Direction)} {c.Speed:0.0} torso/s dir ({c.Direction.x:0.00}, {c.Direction.y:0.00})");
            if (_match == null || _sliceStage != SliceStage.Play || _paused || Autoplay || UsingKeys) return;
            double nowUnix = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
            double age = Math.Max(0.0, Math.Min(0.35, nowUnix - body.SampleTime));
            double at = _match.Time - age;
            var view = _views[k];
            foreach (var c in cuts)
            {
                double t = at - (body.SampleTime - c.Time);
                bool free = !_match.Sides[k].Stunned(t) && _match.Phase is SlicePhase.Arrow or SlicePhase.Waiting or SlicePhase.Dropping;
                _match.Cut(k, t, c.Direction, c.Speed);
                SliceCutSeen?.Invoke(k, t, SpeedSlice.WayOf(c.Direction));
                if (free && view != null) StrokeFor(view, SpeedSlice.WayOf(c.Direction), facingUs: false);
            }
            var moves = _players[k].Moves;
            if (!double.IsNegativeInfinity(moves.Settled)) _match.SawUntil(k, at - (body.SampleTime - moves.Settled));
        }

        /// <summary>A knight's stroke for a way (as the main camera sees it): across = a slash from the side it starts,
        /// down = a chop; the knight facing the camera starts across from its other side.</summary>
        static void StrokeFor(FighterView v, SliceWay way, bool facingUs)
        {
            int from = way is SliceWay.Left or SliceWay.DownLeft ? 1 : -1;
            if (facingUs) from = -from;
            if (way == SliceWay.Down) v.Stroke(Cut.Chop, 1);
            else v.Stroke(Cut.Slash, from);
        }

        /// <summary>Keys and the remote (no camera): ← → ↓ cut that way, Z ↙, X ↘; the camera's lag none.</summary>
        void SliceKeys()
        {
            var kb = Keyboard.current;
            SliceWay? way = null;
            if (RemoteInput.Left || kb != null && kb.leftArrowKey.wasPressedThisFrame) way = SliceWay.Left;
            else if (RemoteInput.Right || kb != null && kb.rightArrowKey.wasPressedThisFrame) way = SliceWay.Right;
            else if (RemoteInput.Down || kb != null && kb.downArrowKey.wasPressedThisFrame) way = SliceWay.Down;
            else if (kb != null && kb.zKey.wasPressedThisFrame) way = SliceWay.DownLeft;
            else if (kb != null && kb.xKey.wasPressedThisFrame) way = SliceWay.DownRight;
            if (way.HasValue)
            {
                bool free = !_match.Sides[0].Stunned(_match.Time);
                _match.Cut(0, _match.Time, SliceLevel.DirectionOf(way.Value), 5f);
                if (free) StrokeFor(_views[0], way.Value, facingUs: false);
            }
            _match.SawUntil(0, _match.Time);
            if (_mode == 1) _match.SawUntil(1, _match.Time);
        }

        double _autoCutAt = double.MaxValue;
        double _autoArrow = double.NaN;
        readonly System.Random _sliceRng = new System.Random(20261208);

        /// <summary>The hero cuts by itself (PerfLab <c>autoplay=1</c>): like a good player, half a second after the arrow,
        /// the wrong way now and then.</summary>
        void SliceAutoplay()
        {
            if (_match.Phase == SlicePhase.Arrow && _match.ArrowAt != _autoArrow)
            {
                _autoArrow = _match.ArrowAt;
                _autoCutAt = _match.ArrowAt + 0.42 + _sliceRng.NextDouble() * 0.3;
            }
            if (_match.Time >= _autoCutAt && _match.Phase == SlicePhase.Arrow)
            {
                _autoCutAt = double.MaxValue;
                var way = _match.Way;
                if (_sliceRng.NextDouble() < 0.06) way = _match.Level.Ways[_sliceRng.Next(_match.Level.Ways.Length)];
                _match.Cut(0, _match.Time, SliceLevel.DirectionOf(way), 5.5f);
                StrokeFor(_views[0], way, facingUs: false);
                if (_match.Phase == SlicePhase.Arrow && _match.Sides[0].Stunned(_match.Time)) _autoCutAt = _match.Sides[0].StunnedUntil + 0.3;
            }
            _match.SawUntil(0, _match.Time);
        }

        // ------------------------------------------------------------------ what happened

        void SliceHandle(SliceEvent e)
        {
            SliceEvents?.Invoke(e);
            var level = _match.Level;
            var view = e.Player >= 0 && e.Player < 2 ? _views[e.Player] : null;
            switch (e.Kind)
            {
                case SliceEventKind.Thing:
                    _sliceView.NewThing(e.Thing, level.Drop);
                    GameAudio.Sfx("sword_slice_drop", 0.55f, 0.95f + Random.Range(-0.05f, 0.05f));
                    break;
                case SliceEventKind.Arrow:
                    _arrowShownAt = Time.unscaledTime;
                    GameAudio.Sfx("sword_slice_arrow", 0.8f);
                    break;
                case SliceEventKind.CpuSwing:
                    if (view != null) StrokeFor(view, e.Way, facingUs: true);
                    GameAudio.Sfx("sword_swish", 0.45f, 1.05f);
                    break;
                case SliceEventKind.Sliced:
                {
                    // the cut through the thing's middle, its plane the winner's stroke on the winner's screen
                    var c = e.Player == 1 && _mode == 1 && _cam2 != null ? _cam2 : cam;
                    var d = _match.CutDirection.sqrMagnitude > 1e-6f ? _match.CutDirection : SliceLevel.DirectionOf(e.Way);
                    var dir = c.transform.right * d.x + c.transform.up * d.y;
                    var normal = Vector3.Cross(dir, c.transform.forward);
                    var at = _sliceView.ThingCentre;
                    _sliceView.Cut(normal);
                    GameAudio.Sfx(SliceSound(SliceLevel.StuffOf(e.Thing)), 0.95f, 1f + Random.Range(-0.06f, 0.06f));
                    bool mine = e.Player == 0 || _mode == 1;
                    _scoredAt[e.Player] = Time.unscaledTime;
                    _lastScorer = e.Player;
                    _pointAt = Time.unscaledTime;
                    if (mine) GameAudio.Sfx("sword_slice_point", 0.7f);
                    PopupAt(at + Vector3.up * 0.35f, mine ? SliceStrings.Point : SliceStrings.TheirPoint, mine ? Sun : Coral);
                    _lastReaction = e.Reaction;
                    HitStop(0.06f);
                    _shake = Mathf.Max(_shake, 0.12f);
                    _kick = Mathf.Max(_kick, 0.6f);
                    world.CheerCrowd(mine ? 0.6f : 0.3f);
                    break;
                }
                case SliceEventKind.Wrong:
                case SliceEventKind.Early:
                {
                    // the blade bounces off: the thing shakes, the cutter reels (a caution countdown over its head)
                    _sliceView.Wobble();
                    view?.Recoil();
                    GameAudio.Sfx("sword_slice_wrong", 0.8f, 1f + Random.Range(-0.05f, 0.05f));
                    if (view != null)
                    {
                        bool human = e.Player == 0 || _mode == 1;
                        string text = e.Kind == SliceEventKind.Early ? SliceStrings.Early : human ? SliceStrings.Wrong : SliceStrings.TheyCutWrong;
                        PopupAt(view.HeadPosition + Vector3.up * 0.45f, text, human ? Coral : Leaf);
                    }
                    break;
                }
                case SliceEventKind.Missed:
                    _sliceView.TakeAway();
                    GameAudio.Sfx("sword_poof", 0.6f);
                    Call(SliceStrings.Missed, null, Sky, 1.1f, 70);
                    break;
                case SliceEventKind.MatchPoint:
                    Call(SliceStrings.MatchPoint, null, e.Player == 0 || _mode == 1 ? Sun : Coral, 1.4f, 90, 0.5f, gold: true);
                    GameAudio.Sfx("sword_slice_matchpoint", 0.8f);
                    GameAudio.Sfx("box_ooh", 0.35f, 1.05f);
                    break;
                case SliceEventKind.Over:
                {
                    GameAudio.StopMusic(0.6f);
                    bool won = e.Player == 0;
                    string text = _mode == 1 ? SliceStrings.PlayerWon(e.Player + 1) : won ? SliceStrings.YouWon : SliceStrings.YouLost;
                    Call(text, SliceStrings.Score(_match.Sides[0].Points, _match.Sides[1].Points), won || _mode == 1 ? Sun : Coral, 3.2f, 140, 0.9f,
                         gold: won || _mode == 1, tint: new Color(1f, 0.5f, 0.45f));
                    _views[e.Player]?.Cheer(4f);
                    GameAudio.Sfx("box_cheer", 0.55f);
                    world.CheerCrowd(1f);
                    break;
                }
            }
        }

        static string SliceSound(SliceStuff s) => s switch
        {
            SliceStuff.Wood => "sword_slice_wood",
            SliceStuff.Egg => "sword_slice_egg",
            SliceStuff.Soft or SliceStuff.Wax => "sword_slice_soft",
            _ => "sword_slice_fruit",
        };

        // ------------------------------------------------------------------ the camera and the glows

        /// <summary>Speed Slice's camera: one player from behind the see-through hero a little to its right, the stand and
        /// the rival in the middle of the screen; two players the screen split (each over their own knight's shoulder); the
        /// results the winner from the front.</summary>
        partial void SliceCamera(float dt)
        {
            if (SplitNow != _split) ApplyViewports();
            var py = Vector3.up * SwordWorld.PlatformY;
            if (_split)
            {
                SplitShots(dt, py);
                return;
            }
            Vector3 pos, look;
            float fov;
            Shot shot;
            if (_sliceStage == SliceStage.Result && _match != null && _match.Winner >= 0)
            {
                // from the winner's front, on the side away from the other knight (both still stand: from straight in
                // front the other's big helmet filled the screen)
                int w = _match.Winner;
                float facing = w == 0 ? 1f : -1f;
                var at = (w == 0 ? SliceHeroAt : SliceRivalAt) + Vector3.up * 0.65f;
                pos = at + new Vector3(-1.5f * facing, 1.2f, 2.3f * facing);
                var right = Vector3.Cross(Vector3.up, (at - pos).normalized).normalized;
                look = at + right * 0.42f;
                fov = 40f;
                shot = Shot.Winner;
            }
            else
            {
                _kick = Mathf.MoveTowards(_kick, 0f, dt * 5f);
                pos = SliceCameraAt + new Vector3(0f, 0f, 0.05f * _kick);
                look = SliceLook;
                fov = SliceFov - 1.5f * _kick;
                shot = Shot.Duel;
            }
            Ghost(shot == Shot.Duel);
            Aim(cam, ref _camPos, ref _camRot, pos + py, look + py, fov, shot, dt, true);
            _camStarted = true;
        }

        /// <summary>The one-player camera (m from the platform's middle): behind the hero and to its right, high enough to
        /// look past its head at the stand and the rival.</summary>
        public static readonly Vector3 SliceCameraAt = new Vector3(0.75f, 1.95f, -3.05f), SliceLook = new Vector3(-0.05f, 0.85f, 0.5f);
        public const float SliceFov = 40f;

        partial void SliceGlows()
        {
            if (_match == null || _sliceStage != SliceStage.Play) return;
            for (int i = 0; i < 2; i++)
            {
                var v = _views[i];
                if (v != null && _match.Sides[i].Stunned(_match.Time)) _fx.DizzyStars(v.HeadPosition + Vector3.up * 0.12f, Time.time);
            }
            if (_match.Phase == SlicePhase.Arrow && _sliceView != null && _sliceView.HasThing)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin((Time.unscaledTime - _arrowShownAt) * 9f);
                _fx.Glow(_sliceView.ThingCentre, 0.55f + 0.08f * pulse, new Color(1f, 0.85f, 0.35f, 0.12f + 0.08f * pulse));
            }
        }
    }
}
