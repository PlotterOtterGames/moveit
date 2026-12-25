using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>
    /// Where Dueli! starts: slowly along the field, the two games as pictures in
    /// front, how far you are on each, one player or two. The remote: ← → ↑ ↓ and OK; the body: a cut sideways turns to the next game, a
    /// strong cut down through its picture starts it.
    /// </summary>
    public sealed class BladeMenuMode : BladeMode
    {
        static int _mode, _players = 1;
        readonly int[] _level = new int[2];
        readonly float[] _near = new float[2];
        int _row;
        float _t, _since, _chosen = -1f, _slideAgain;

        public override int People => _players;
        public int Chosen => _mode;
        public int Level => _level[_mode];

        public BladeMenuMode(BladeGame game, BladeModeKind from) : base(game)
        {
            if (from >= 0) _mode = Mathf.Min((int)from, 1);
            _level[0] = G.Progress.DuelOpen;
            _level[1] = G.Progress.CutOpen;
            G.Stage.Light(0);
            GameAudio.PlayMusic("blade");
        }

        public override void Leave()
        {
            GameAudio.StopMusic(0.5f);
        }

        int Open => _mode == 0 ? G.Progress.DuelOpen : G.Progress.CutOpen;
        int Done => _mode == 0 ? G.Progress.Duel : G.Progress.Cut;

        void Turn(int by)
        {
            _mode = (_mode + by + 2) % 2;
            _since = 0f;
            BladeSounds.Play("pick", 0.55f);
        }

        public override void Step(float dt)
        {
            _t += dt;
            _since += dt;
            _slideAgain -= dt;
            for (int i = 0; i < 2; i++) _near[i] = Mathf.Lerp(_near[i], i == _mode ? 1f : 0f, Smooth(13f, dt));
            BladeShots.Round(_t).Use(G.View);
            G.Fx.Step(dt, G.View);

            if (_chosen >= 0f)
            {
                _chosen += dt * 1.7f;
                if (_chosen >= 1f) G.Open((BladeModeKind)_mode, _level[_mode], _players);
                return;
            }
            bool levels = _players == 1;   // (two play each other: no ladder)
            int down = RemoteInput.Down ? 1 : RemoteInput.Up ? -1 : 0, across = RemoteInput.Right ? 1 : RemoteInput.Left ? -1 : 0;
            if (down != 0)
            {
                int row = _row + down;
                if (row == 1 && !levels) row += down;
                row = Mathf.Clamp(row, 0, 2);
                if (row != _row) { _row = row; BladeSounds.Play("pick", 0.4f, 1.1f); }
            }
            if (across != 0)
            {
                if (_row == 0) Turn(across);
                else if (_row == 1)
                {
                    int to = Mathf.Clamp(_level[_mode] + across, 0, Open);
                    if (to != _level[_mode]) { _level[_mode] = to; BladeSounds.Play("pick", 0.5f, 1.05f); }
                }
                else { _players = across > 0 ? 2 : 1; BladeSounds.Play("pick", 0.5f, 0.95f); }
            }
            bool go = RemoteInput.Confirm && _t > 0.3f;
            var p = G.Players[0];
            if (p.Source == "camera" && !p.Away && _t > 1f)
                foreach (var c in p.Cuts)
                {
                    if (c.Cut.Speed < BladeRules.MediumFrom) continue;
                    if (Mathf.Abs(c.Cut.Way.x) > 0.82f) { if (_slideAgain <= 0f) { Turn(c.Cut.Way.x > 0f ? 1 : -1); _row = 0; _slideAgain = 0.55f; } }
                    else if (c.Cut.Way.y < -0.8f && _since > 0.6f) go = true;
                }
            if (!go) return;
            _chosen = 0f;
            BladeSounds.Swish(16f, true);
            BladeSounds.Play("choose", 0.8f);
        }

        /// <summary>Tests: this game, this one, for so many.</summary>
        public void Set(int mode, int players) { _mode = mode; _players = players; _row = 0; _since = 0f; }

        public override void Draw(BladeHud hud)
        {
            hud.Menu(new BladeHud.MenuLook
            {
                Mode = _mode, Row = _row, Level = _level[_mode], Open = Open, Done = Done, Players = _players, Progress = G.Progress, Clock = _t, Since = _since,
                Chosen = Mathf.Max(0f, _chosen), Camera = G.Players[0].Source == "camera", Near = _near,
            });
            if (_chosen < 0f) hud.Keys(Mathf.Clamp01(_t * 2f - 1f));
        }
    }
}
