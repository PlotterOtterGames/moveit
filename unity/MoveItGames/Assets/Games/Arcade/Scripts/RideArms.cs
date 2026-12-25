using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Arcade
{
    /// <summary>
    /// A player as the camera sees them: every new picture read for the rules (<see cref="Reader"/>), and between the pictures the hands on the camera's own clock for the figure in the car
    /// (as Boks!'s gloves). Everything in torso lengths from the middle of the shoulders.
    /// </summary>
    public sealed class RideArms
    {
        public readonly RideReader Reader = new RideReader();
        readonly HandInterpolator _left = New(), _right = New();
        static HandInterpolator New() => new HandInterpolator(1f, 4f, 2f) { Margin = 0.5f, MaxExtrapolation = 0.08f, AheadUnit = 1f };
        double _sample;
        float _seen = -10f, _sure, _down, _lean;
        Vector2 _elbowL, _elbowR;
        Body _body;
        public RidePose Last { get; private set; }

        public void Reset() { _left.Reset(); _right.Reset(); Reader.Reset(); _sample = 0; _sure = 0f; }

        /// <summary>A new picture of them, if there is one: true, and <see cref="Last"/> is it (its T the camera's time).</summary>
        public bool Read(Body body)
        {
            if (body != _body) { _body = body; Reset(); }
            if (body == null || !body.IsTracking || body.SampleTime == _sample) return false;
            _sample = body.SampleTime;
            var raw = body.Raw;
            Vector2 At(Joint j) => raw[(int)j];
            float Sure(Joint j) => body.Visibility[(int)j];
            Vector2 shoulders = (At(Joint.LeftShoulder) + At(Joint.RightShoulder)) * 0.5f, hips = (At(Joint.LeftHip) + At(Joint.RightHip)) * 0.5f;
            Last = Reader.Read(body.SampleTime, shoulders, hips, At(Joint.LeftWrist), Sure(Joint.LeftWrist), At(Joint.RightWrist), Sure(Joint.RightWrist), At(Joint.LeftElbow), At(Joint.RightElbow));
            double now = Time.unscaledTimeAsDouble;
            if (Last.SureL) _left.Sample(body.SampleTime, Last.HandL, true, now);
            if (Last.SureR) _right.Sample(body.SampleTime, Last.HandR, true, now);
            _elbowL = Vector2.Lerp(_elbowL, Last.ElbowL, 0.7f);
            _elbowR = Vector2.Lerp(_elbowR, Last.ElbowR, 0.7f);
            _seen = Time.unscaledTime;
            return true;
        }

        /// <summary>What they do this frame.</summary>
        public RiderDoes Step(float dt)
        {
            bool there = _left.HasSample && _right.HasSample && Time.unscaledTime - _seen < 0.5f;
            _sure = Mathf.MoveTowards(_sure, there ? 1f : 0f, dt * (there ? 6f : 3f));
            var d = new RiderDoes { Free = _sure, Bent = true, ElbowL = _elbowL, ElbowR = _elbowR };
            if (_left.HasSample && _right.HasSample)
            {
                double now = Time.unscaledTimeAsDouble;
                d.HandL = _left.Evaluate(now, dt, out _);
                d.HandR = _right.Evaluate(now, dt, out _);
            }
            float k = 1f - Mathf.Exp(-22f * dt);
            _down = Mathf.Lerp(_down, there ? Last.Down : 0f, k);
            _lean = Mathf.Lerp(_lean, there ? Last.Lean : 0f, k);
            d.Down = Mathf.Max(0f, _down - 0.05f);
            d.Lean = _lean;
            return d;
        }
    }
}
