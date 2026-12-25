using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Runner
{
    /// <summary>
    /// What the player does this frame, from the camera (every pose the camera sent, through <see cref="RunnerReader"/>) or from the
    /// keys. The reader starts where the player stood in the last moments before the run, so raising the hands to start and stepping
    /// back into place don't count.
    /// </summary>
    public sealed class RunnerInput
    {
        public readonly RunnerReader Reader = new RunnerReader();
        readonly BodyInput _input;
        readonly List<Vector3> _lately = new List<Vector3>();   // x, y of the torso's middle, its length
        readonly List<double> _latelyAt = new List<double>();
        double _last = -1;
        int _jumps;

        /// <summary>-1, 0, 1.</summary>
        public int Lane { get; private set; }
        public bool Jump { get; private set; }
        public bool Duck { get; private set; }
        /// <summary>The body between the lanes: how far off its lane's middle (torso lengths, + right), above standing height.</summary>
        public float Aside { get; private set; }
        public float Up { get; private set; }
        public bool ByCamera => !_input.UsingKeyboard && Reader.Ready;

        public RunnerInput(BodyInput input) { _input = input; }

        /// <summary>From here on the player stands in the middle lane.</summary>
        public void Begin()
        {
            _input.Gestures?.Recenter();
            _input.ResetLane();
            Lane = 0;
            Jump = Duck = false;
            Aside = Up = 0f;
            float torso = _input.Gestures != null && _input.Gestures.IsCalibrated ? _input.Gestures.BaselineTorso : 0f;
            if (_lately.Count >= 3)
                Reader.Start(Middle(0), Middle(1), torso > 0.01f ? torso : Middle(2));
            else Reader.Stop();
            _jumps = Reader.Jumps;
        }

        float Middle(int axis)
        {
            var v = new List<float>(_lately.Count);
            foreach (var p in _lately) v.Add(p[axis]);
            v.Sort();
            return v[v.Count / 2];
        }

        public void Read()
        {
            var g = _input.Gestures;
            var body = g != null ? g.Body : null;
            if (body != null && body.SampleTime > _last)
            {
                _last = body.SampleTime;
                Vector3 s = (body.Raw[(int)Joint.LeftShoulder] + body.Raw[(int)Joint.RightShoulder]) * 0.5f, h = (body.Raw[(int)Joint.LeftHip] + body.Raw[(int)Joint.RightHip]) * 0.5f;
                var m = (s + h) * 0.5f;
                _lately.Add(new Vector3(m.x, m.y, Vector2.Distance(s, h)));
                _latelyAt.Add(_last);
                while (_latelyAt.Count > 0 && _last - _latelyAt[0] > 0.6) { _latelyAt.RemoveAt(0); _lately.RemoveAt(0); }
                if (Reader.Ready) Reader.Read(_last, m.x, m.y);
                else if (g.IsCalibrated && !_input.UsingKeyboard && _lately.Count >= 3)
                {
                    // stepped in during a run the keys started, or the title's first look at them
                    Reader.Start(g.BaselineX, g.BaselineY, g.BaselineTorso);
                    _jumps = Reader.Jumps;
                }
            }
            if (body == null) { _lately.Clear(); _latelyAt.Clear(); }
            if (ByCamera)
            {
                Lane = Reader.Lane;
                Jump = Reader.Jumps != _jumps;
                Duck = Reader.Ducking;
                Up = Reader.Up;
                // over the lane's middle nothing, toward the next lane that way
                Aside = Reader.Side - Lane * 0.85f;
            }
            else
            {
                Lane = _input.Lane;
                Jump = _input.JumpTriggered && _input.UsingKeyboard;
                Duck = _input.Crouching && _input.UsingKeyboard;
                Aside = Up = 0f;
            }
            _jumps = Reader.Jumps;
        }

        /// <summary>The game plays itself (tests, the box's measurements).</summary>
        public void Pilot(int lane, bool jump, bool duck) { Lane = lane; Jump = jump; Duck = duck; Aside = Up = 0f; }

        /// <summary>Nobody is there (a pause, a new player): the next one is measured anew.</summary>
        public void Forget() { Reader.Stop(); _lately.Clear(); _latelyAt.Clear(); }
    }
}
