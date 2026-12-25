using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Space
{
    /// <summary>The player's moves: the camera's body (<see cref="BodyReader"/>), else the keys: ↑ runs, ← → turn, space jumps, Shift held is the jetpack (then ↑ ↓ climb and dive).</summary>
    public sealed class ExploreInput
    {
        public readonly BodyReader Reader = new BodyReader();
        public Moves Moves { get; private set; }
        public bool ByCamera { get; private set; }
        /// <summary>For how long nobody has done anything (s).</summary>
        public float Quiet { get; private set; } = 100f;
        /// <summary>The arms from their shoulders (torso lengths, x to the right, y up); null: not seen.</summary>
        public Vector2? Left { get; private set; }
        public Vector2? Right { get; private set; }

        double _last = -1;
        int _track;
        float _roll, _climb, _turn, _keysAt = -100f;

        /// <summary>He stands upright and in the middle now.</summary>
        public void Start(Body body) { if (body != null) Reader.Start(body.Raw); }

        public void Read(Body body, float dt)
        {
            if (body == null) { if (_track != 0) Reader.Forget(); _track = 0; Left = Right = null; }
            else
            {
                if (body.Id != _track) { Reader.Forget(); _track = body.Id; _last = -1; }
                if (body.SampleTime > _last)
                {
                    _last = body.SampleTime;
                    Reader.Read(_last, body.Raw, body.Visibility);
                    float torso = Mathf.Max(0.02f, Vector2.Distance((body.Raw[(int)Joint.LeftShoulder] + body.Raw[(int)Joint.RightShoulder]) * 0.5f, (body.Raw[(int)Joint.LeftHip] + body.Raw[(int)Joint.RightHip]) * 0.5f));
                    Vector2 l = (body.Raw[(int)Joint.LeftWrist] - body.Raw[(int)Joint.LeftShoulder]) / torso, r = (body.Raw[(int)Joint.RightWrist] - body.Raw[(int)Joint.RightShoulder]) / torso;
                    float k = 0.45f;
                    if (body.Visibility[(int)Joint.LeftWrist] > 0.4f) Left = Left.HasValue ? Vector2.Lerp(Left.Value, l, k) : l;
                    if (body.Visibility[(int)Joint.RightWrist] > 0.4f) Right = Right.HasValue ? Vector2.Lerp(Right.Value, r, k) : r;
                }
            }

            var q = Keyboard.current;
            bool L = false, R = false, U = false, D = false, jets = false, jump = false;
            if (q != null)
            {
                L = q.leftArrowKey.isPressed; R = q.rightArrowKey.isPressed; U = q.upArrowKey.isPressed; D = q.downArrowKey.isPressed;
                jets = q.leftShiftKey.isPressed || q.rightShiftKey.isPressed || q.fKey.isPressed;
                jump = q.spaceKey.wasPressedThisFrame;
            }
            if (L || R || U || D || jets || jump) _keysAt = Time.unscaledTime;
            float s = 1f - Mathf.Exp(-dt / 0.09f), x = (R ? 1f : 0f) - (L ? 1f : 0f), y = (U ? 1f : 0f) - (D ? 1f : 0f);
            _roll += (x - _roll) * s;
            _climb += (y - _climb) * s;
            _turn += (x - _turn) * s;
            bool keys = Time.unscaledTime - _keysAt < 1.2f;
            ByCamera = body != null && !keys;
            bool leap = Reader.TakeJump();
            Moves = ByCamera
                ? new Moves { Wings = Reader.Flying, Roll = Reader.Wings.Roll, Climb = Reader.Wings.Climb, Run = Reader.Run, Turn = Reader.Turn, Jump = leap }
                : new Moves { Wings = jets, Roll = _roll, Climb = _climb, Run = U && !jets ? 1f : 0f, Turn = _turn, Jump = jump };
            Quiet = body != null || keys ? 0f : Quiet + dt;
        }
    }
}
