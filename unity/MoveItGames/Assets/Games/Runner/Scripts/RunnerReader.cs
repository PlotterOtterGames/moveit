using UnityEngine;

namespace MoveIt.Games.Runner
{
    /// <summary>
    /// The camera's body as Vrapo!'s moves (2026-12-23): the lane, the jump, the duck, and how the body moves between them. No engine:
    /// tested on simulated bodies and on the box's recordings (RunnerReaderTests, tools/motion/runner_bench).
    ///
    /// A jump is told by its push-off. The knees dip, then the body shoots up: that is a jump well before the feet are off the
    /// floor, and in the two real jumps on the box's recordings (2026-11-01: 0.11 and 0.16 torso lengths of dip, 0.37 and 0.30 of
    /// rise) it is there two to three pictures sooner than the rise above standing height that <see cref="MoveIt.Motion.BodyGestures"/> waits
    /// for. Standing up from a duck also shoots up; it starts deeper or after a stay, and has to pass standing height still fast.
    ///
    /// It reads the camera's own samples (the pose engine has smoothed them once already): the speed is the slope of a line
    /// through the last <see cref="SlopeSeconds"/>, and a jump goes up over two steps in a row, so one odd picture can't be one. Everything is in torso lengths.
    /// </summary>
    public sealed class RunnerReader
    {
        // the lanes: as BodyGestures' (a step of about a foot; tried and kept), read from the samples
        public float LaneEnter = 0.55f, LaneExit = 0.35f, LaneAhead = 0.1f, LaneAheadMost = 0.2f, LaneAheadFrom = 0.3f;
        // the jump
        public float SlopeSeconds = 0.075f;
        public float PushSpeed = 1.5f, PushRise = 0.10f;     // up from a short dip, over two steps at least, still speeding up
        public float StepLeast = 0.9f;                        // each of the last two steps at least this fast
        public float DipLeast = 0.05f, DipMost = 0.28f, DipSeconds = 0.65f;
        public float HopSpeed = 1.5f, HopRise = 0.10f;       // straight up, no dip to speak of
        public float StandSpeed = 2.2f, StandRise = 0.06f;   // out of a duck
        public float SlowRise = 0.19f, SlowSpeed = 0.7f;     // a slow one: simply that much higher than half a second ago
        public float JumpAgain = 0.30f;
        // the duck
        public float DuckEnter = 0.28f, DuckExit = 0.15f, DuckSpeed = 1.9f, DuckDrop = 0.17f, DuckAfterJump = 0.22f;
        public float Follow = 0.25f;                          // the standing height follows slow changes, per second

        /// <summary>-1, 0, 1 as on the screen.</summary>
        public int Lane { get; private set; }
        /// <summary>From where the run started, + right, and above standing height (torso lengths).</summary>
        public float Side { get; private set; }
        public float Up { get; private set; }
        public float SideSpeed { get; private set; }
        public float UpSpeed { get; private set; }
        public bool Ducking { get; private set; }
        /// <summary>How many jumps so far; the latest one's capture time.</summary>
        public int Jumps { get; private set; }
        public double JumpAt { get; private set; } = -10;
        public bool Ready { get; private set; }

        const int Keep = 48;
        readonly double[] _t = new double[Keep];
        readonly float[] _x = new float[Keep], _y = new float[Keep];
        int _n;
        float _x0, _y0, _unit = 1f;
        double _duckAt = -10, _landAt = -10;
        bool _up;

        /// <summary>Where the body stands now is the middle lane, at standing height (view units; the torso's length is the measure).</summary>
        public void Start(float x, float y, float torso)
        {
            _x0 = x;
            _y0 = y;
            _unit = Mathf.Max(0.02f, torso);
            _n = 0;
            Lane = 0;
            Side = Up = SideSpeed = UpSpeed = 0f;
            Ducking = _up = false;
            JumpAt = _duckAt = _landAt = -10;
            Ready = true;
        }

        public void Stop() => Ready = false;

        /// <summary>One picture: the torso's middle (shoulders and hips) at its capture time.</summary>
        public void Read(double t, float x, float y)
        {
            if (!Ready) return;
            if (_n > 0 && t - Time(0) < 0.008) return;
            if (_n > 0 && t - Time(0) > 0.4) { _n = 0; _up = false; }      // it was away: no speed across the gap
            for (int i = Mathf.Min(_n, Keep - 1); i > 0; i--) { _t[i] = _t[i - 1]; _x[i] = _x[i - 1]; _y[i] = _y[i - 1]; }
            _t[0] = t;
            _x[0] = (x - _x0) / _unit;
            _y[0] = (y - _y0) / _unit;
            _n = Mathf.Min(_n + 1, Keep);
            Side = _x[0];
            Up = _y[0];
            SideSpeed = Slope(_x);
            UpSpeed = Slope(_y);
            Lanes();
            Heights(t);
            if (!_up && !Ducking && Mathf.Abs(UpSpeed) < 0.3f && Mathf.Abs(Up) < 0.15f && _n > 1)
                _y0 += _y[0] * _unit * Mathf.Min(1f, Follow * (float)(t - _t[1]));
        }

        double Time(int back) => _t[back];

        float Slope(float[] v)
        {
            int m = 1;
            while (m < _n && (m < 3 || _t[0] - _t[m] <= SlopeSeconds) && _t[0] - _t[m] < 0.15) m++;
            if (m < 2) return 0f;
            double mt = 0, mv = 0;
            for (int i = 0; i < m; i++) { mt += _t[i] - _t[0]; mv += v[i]; }
            mt /= m; mv /= m;
            double a = 0, b = 0;
            for (int i = 0; i < m; i++) { double d = _t[i] - _t[0] - mt; a += d * (v[i] - mv); b += d * d; }
            return b > 1e-9 ? (float)(a / b) : 0f;
        }

        void Lanes()
        {
            float s = Side;
            if (Mathf.Abs(s) > LaneAheadFrom) s += Mathf.Clamp(SideSpeed * LaneAhead, -LaneAheadMost, LaneAheadMost);
            if (Lane == 0) Lane = s > LaneEnter ? 1 : s < -LaneEnter ? -1 : 0;
            else if (Lane == 1) Lane = s < -LaneEnter ? -1 : s < LaneExit ? 0 : 1;
            else Lane = s > LaneEnter ? 1 : s > -LaneExit ? 0 : -1;
        }

        void Heights(double t)
        {
            // the dip behind this rise: how deep, how long ago the body left standing height
            float low = _y[0];
            int at = 0;
            for (int i = 1; i < _n && t - _t[i] < DipSeconds; i++)
            {
                if (_y[i] < low) { low = _y[i]; at = i; }
                else if (_y[i] > low + 0.05f && i > at + 1) break;      // the slope down into it
            }
            float rise = _y[0] - low;
            bool stayed = false;
            for (int i = at; i < _n; i++)
            {
                if (_y[i] > -DipLeast) break;
                if (t - _t[i] > DipSeconds) { stayed = true; break; }
            }
            // in the recordings somebody's guard coming up lifts the shoulders in one step and stops there; a push goes on, faster
            float a = _n > 2 ? (_y[0] - _y[1]) / Mathf.Max(0.008f, (float)(_t[0] - _t[1])) : 0f;
            float b = _n > 2 ? (_y[1] - _y[2]) / Mathf.Max(0.008f, (float)(_t[1] - _t[2])) : 0f;
            bool going = a > StepLeast && b > StepLeast, faster = a > 0.8f * b;
            float lately = 9f;
            for (int i = 1; i < _n && t - _t[i] < 0.5; i++) lately = Mathf.Min(lately, _y[i]);
            bool dipped = low < -DipLeast;
            bool deep = low < -DipMost || stayed || Ducking && t - _duckAt > 0.35;

            if (!_up && t - JumpAt > JumpAgain)
            {
                bool push = dipped && !deep && rise > PushRise && UpSpeed > PushSpeed && going && faster;
                bool hop = !dipped && Up > HopRise && UpSpeed > HopSpeed && going;
                bool stand = deep && Up > StandRise && UpSpeed > StandSpeed && going;
                bool slow = !deep && Up > SlowRise && Up - lately > SlowRise && UpSpeed > SlowSpeed && _y[1] - lately > SlowRise * 0.4f;
                if (push || hop || stand || slow)
                {
                    Ducking = false;
                    _up = true;
                    JumpAt = t;
                    Jumps++;
                    return;
                }
            }
            if (_up)
            {
                // down again: back at standing height, or it never went up (a second of grace is plenty)
                if (t - JumpAt > 0.12 && Up < 0.08f && UpSpeed < 0.2f || t - JumpAt > 1.0) { _up = false; _landAt = t; }
                return;
            }
            if (!Ducking && t - _landAt > DuckAfterJump && (Up < -DuckEnter || UpSpeed < -DuckSpeed && Up < -DuckDrop))
            {
                Ducking = true;
                _duckAt = t;
            }
            else if (Ducking && Up > -DuckExit) Ducking = false;
        }
    }
}
