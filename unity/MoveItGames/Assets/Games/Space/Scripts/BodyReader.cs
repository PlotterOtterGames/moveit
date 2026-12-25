using MoveIt.Games.Runner;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Space
{
    /// <summary>
    /// The player's body as the astronaut's moves, from the camera's own samples. Arms out to the sides (or straight up): the jetpack, steered with them
    /// (<see cref="WingReader"/>); arms down: on foot. There, running on the spot runs, leaning or a step aside turns, a jump jumps (Vrapo!'s reader: the
    /// push-off itself). Arms that swing while one runs are bent and near the body: they never start the jetpack.
    /// </summary>
    public sealed class BodyReader
    {
        /// <summary>Arms out: each wrist this far outside its shoulder and no lower than this under it (torso lengths), for so long (s).</summary>
        public const float OutFrom = 0.62f, OutLow = -0.62f, OutSeconds = 0.10f;
        /// <summary>Straight up: both wrists this far over the shoulders.</summary>
        public const float UpFrom = 0.62f;
        /// <summary>In again: hanging, or both wrists this near and under the shoulders, for so long (s).</summary>
        public const float InFrom = 0.38f, InLow = -0.35f, InSeconds = 0.16f;
        /// <summary>The lean that turns (degrees from upright: nothing below, all of it), the step aside (torso lengths).</summary>
        public const float LeanDead = 6f, LeanFull = 20f, StepDead = 0.30f, StepFull = 0.80f;
        /// <summary>A step on the spot: one knee, ankle or (when the legs can't be seen) wrist this much higher than the other (torso lengths).</summary>
        public const float KneeLift = 0.09f, AnkleLift = 0.12f, ArmSwing = 0.20f;
        /// <summary>A knee this high runs with the first step; smaller ones need a second step within <see cref="Again"/> seconds.</summary>
        public const float Clearly = 0.17f, Again = 0.85f;
        /// <summary>This many steps a second is a full run.</summary>
        public const float FullCadence = 3.2f;

        public readonly WingReader Wings = new WingReader();
        public readonly RunnerReader Torso = new RunnerReader();

        public bool Flying { get; private set; }
        public float Run { get; private set; }
        public float Turn { get; private set; }
        public int Steps { get; private set; }

        double _at = -1, _out = -1, _in = -1, _stepAt = -10, _legAt = -10, _liftAt = -10;
        float _every = 0.4f, _torso;
        int _leg, _arm, _jumps;
        // the last two pictures' knees, ankles, wrists (one over the other): a glitch lasts a picture
        readonly Vector3[] _was = new Vector3[2];

        /// <summary>How the player stands now is upright, in the middle.</summary>
        public void Start(Vector3[] joints)
        {
            Middle(joints, out var s, out var h, out _torso);
            Torso.Start((s.x + h.x) * 0.5f, (s.y + h.y) * 0.5f, _torso);
            _jumps = Torso.Jumps;
        }

        static void Middle(Vector3[] j, out Vector3 s, out Vector3 h, out float torso)
        {
            Vector3 ls = j[(int)Joint.LeftShoulder], rs = j[(int)Joint.RightShoulder];
            s = (ls + rs) * 0.5f;
            h = (j[(int)Joint.LeftHip] + j[(int)Joint.RightHip]) * 0.5f;
            torso = Mathf.Max(Vector2.Distance(new Vector2(s.x, s.y), new Vector2(h.x, h.y)), Mathf.Abs(rs.x - ls.x) * 1.15f);
        }

        /// <summary>A jump since the last time it was asked.</summary>
        public bool TakeJump()
        {
            if (Torso.Jumps == _jumps) return false;
            _jumps = Torso.Jumps;
            return true;
        }

        public void Read(double at, Vector3[] joints, float[] visible)
        {
            if (at <= _at) return;
            float dt = _at < 0 ? 0.033f : Mathf.Clamp((float)(at - _at), 0.005f, 0.2f);
            _at = at;
            if (!Torso.Ready) Start(joints);
            Wings.Read(at, joints, visible);
            Middle(joints, out var s, out var h, out float torso);
            if (torso < 0.02f) return;
            _torso += (torso - _torso) * 0.1f;
            Torso.Read(at, (s.x + h.x) * 0.5f, (s.y + h.y) * 0.5f);

            Arms(at, joints, visible);
            Legs(at, joints, visible);

            // a lean or a step aside, whichever is more
            float lean = Mathf.Atan2(s.x - h.x, Mathf.Max(0.02f, s.y - h.y)) * Mathf.Rad2Deg;
            float a = Beyond(lean, LeanDead, LeanFull), b = Beyond(Torso.Side, StepDead, StepFull);
            float turn = Mathf.Abs(a) > Mathf.Abs(b) ? a : b;
            Turn += (turn - Turn) * (1f - Mathf.Exp(-dt / 0.06f));
        }

        void Arms(double at, Vector3[] j, float[] visible)
        {
            if (visible[(int)Joint.LeftWrist] < 0.35f || visible[(int)Joint.RightWrist] < 0.35f) { _out = -1; return; }
            Vector3 ls = j[(int)Joint.LeftShoulder], rs = j[(int)Joint.RightShoulder], lw = j[(int)Joint.LeftWrist], rw = j[(int)Joint.RightWrist];
            float side = rs.x >= ls.x ? 1f : -1f;   // (somebody with their back to the TV)
            float ol = (ls.x - lw.x) * side / _torso, or = (rw.x - rs.x) * side / _torso;
            float hl = (lw.y - ls.y) / _torso, hr = (rw.y - rs.y) / _torso;
            bool wide = ol > OutFrom && or > OutFrom && hl > OutLow && hr > OutLow;
            // (leaning far over in the air: the line of the arms is steep, but they are still far apart)
            bool line = new Vector2(rw.x - lw.x, rw.y - lw.y).magnitude / _torso > 2.0f;
            bool up = hl > UpFrom && hr > UpFrom;
            if (!Flying)
            {
                if (!wide && !up) { _out = -1; return; }
                if (_out < 0) _out = at;
                if (at - _out < OutSeconds) return;
                Flying = true;
                _in = -1;
                Run = 0f;
                return;
            }
            bool near = Wings.Resting || !line && !up && ol < InFrom && or < InFrom && hl < InLow && hr < InLow;
            if (!near) { _in = -1; return; }
            if (_in < 0) _in = at;
            if (at - _in < InSeconds) return;
            Flying = false;
            _out = -1;
        }

        void Legs(double at, Vector3[] j, float[] visible)
        {
            if (Flying) { Run = 0f; _leg = _arm = 0; return; }
            float sure = Mathf.Min(visible[(int)Joint.LeftKnee], visible[(int)Joint.RightKnee]);
            if (sure >= 0.3f)
            {
                float knee = Middle(ref _was[0].x, ref _was[1].x, (j[(int)Joint.LeftKnee].y - j[(int)Joint.RightKnee].y) / _torso);
                float ankle = Middle(ref _was[0].y, ref _was[1].y, Mathf.Min(visible[(int)Joint.LeftAnkle], visible[(int)Joint.RightAnkle]) >= 0.3f ? (j[(int)Joint.LeftAnkle].y - j[(int)Joint.RightAnkle].y) / _torso : 0f);
                int side = knee > KneeLift || ankle > AnkleLift ? 1 : knee < -KneeLift || ankle < -AnkleLift ? -1 : 0;
                if (side != 0 && side != _leg)
                {
                    if (_leg != 0) { StepTaken(at); _legAt = at; }
                    _leg = side;
                    _liftAt = at;
                }
                // a knee that goes up high starts him before the other foot has moved
                if (Run <= 0f && side != 0 && at - _liftAt < 0.35 && Mathf.Max(Mathf.Abs(knee), Mathf.Abs(ankle) * 0.8f) > Clearly)
                {
                    _stepAt = _legAt = at;
                    _every = 0.45f;
                    Run = 0.6f;
                }
            }
            float swing = Middle(ref _was[0].z, ref _was[1].z, (j[(int)Joint.LeftWrist].y - j[(int)Joint.RightWrist].y) / _torso);
            int arm = swing > ArmSwing ? 1 : swing < -ArmSwing ? -1 : 0;
            if (arm != 0 && arm != _arm)
            {
                if (_arm != 0 && at - _legAt > 0.7) StepTaken(at);
                _arm = arm;
                _liftAt = at;
            }
            double since = at - _stepAt;
            if (since > Mathf.Max(0.42f, _every * 1.7f)) Run = 0f;
            // (a foot lifted a while ago and one lifted now are not a run)
            if (at - _liftAt > 1.0) _leg = _arm = 0;
        }

        static float Middle(ref float a, ref float b, float now)
        {
            float m = Mathf.Max(Mathf.Min(a, b), Mathf.Min(Mathf.Max(a, b), now));
            a = b;
            b = now;
            return m;
        }

        void StepTaken(double at)
        {
            float since = (float)(at - _stepAt);
            _stepAt = at;
            Steps++;
            if (since < 0.10f) return;
            if (since > Again) return;
            // from the second step on he is as quick as the legs
            _every = Mathf.Lerp(_every, since, 0.6f);
            Run = Mathf.Clamp(1f / (_every * FullCadence), 0.45f, 1f);
        }

        public void Forget()
        {
            Wings.Forget();
            Torso.Stop();
            Flying = false;
            Run = Turn = 0f;
            _at = _out = _in = -1;
            _stepAt = _legAt = _liftAt = -10;
            _leg = _arm = 0;
        }

        static float Beyond(float v, float dead, float full) => Mathf.Sign(v) * Mathf.Clamp01((Mathf.Abs(v) - dead) / (full - dead));
    }
}
