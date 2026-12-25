using System;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Space
{
    /// <summary>
    /// The arms as wings, from the camera's own samples: one arm lower than the other leans him that way, both higher climb, both lower dive. It is the
    /// line between the wrists and their middle's height, so arms stretched out, bent, or held in front like a steering wheel all fly. Arms hanging down rest:
    /// nobody steers. A pose model's glitch lasts a picture or two: a sample that jumps further than an arm goes in a picture waits for the next one.
    /// </summary>
    public sealed class WingReader
    {
        /// <summary>The line between the wrists: nothing below, full over (degrees).</summary>
        public const float RollDead = 4f, RollFull = 30f;
        /// <summary>The wrists' middle against the shoulders, in torso lengths: level there, nothing within, full climb and full dive.</summary>
        public const float Level = -0.17f, ClimbDead = 0.12f, ClimbFull = 0.52f, DiveFull = 0.55f;
        /// <summary>Both wrists this far under the shoulders, and near each other, are arms hanging down.</summary>
        public const float RestBelow = 0.86f, RestWide = 1.25f;

        public float Roll { get; private set; }
        public float Climb { get; private set; }
        /// <summary>The arms hang: nobody steers.</summary>
        public bool Resting { get; private set; } = true;
        /// <summary>For how long already (s).</summary>
        public float Rested { get; private set; }
        /// <summary>How sure it is of the arms (0..1): fades out when the camera loses them.</summary>
        public float Sure { get; private set; }
        /// <summary>The wings flung from one side to the other (+ right): read once by <see cref="TakeFling"/>.</summary>
        int _fling;

        readonly Vector2[] _last = new Vector2[3];  // (roll in degrees, height)
        int _count;
        double _at = -1, _seen = -1, _wasFull = -1, _flungAt = -10;
        int _full;

        public int TakeFling() { int f = _fling; _fling = 0; return f; }

        /// <summary>One sample. <paramref name="at"/>: the camera's time.</summary>
        public void Read(double at, Vector3[] joints, float[] visible)
        {
            if (at <= _at) return;
            float dt = _at < 0 ? 0.033f : Mathf.Clamp((float)(at - _at), 0.005f, 0.2f);
            _at = at;
            Vector3 ls = joints[(int)Joint.LeftShoulder], rs = joints[(int)Joint.RightShoulder], lw = joints[(int)Joint.LeftWrist], rw = joints[(int)Joint.RightWrist];
            var s = (ls + rs) * 0.5f;
            var h = (joints[(int)Joint.LeftHip] + joints[(int)Joint.RightHip]) * 0.5f;
            float torso = Vector2.Distance(new Vector2(s.x, s.y), new Vector2(h.x, h.y));
            torso = Mathf.Max(torso, Mathf.Abs(rs.x - ls.x) * 1.15f);
            bool sure = torso > 0.02f && visible[(int)Joint.LeftWrist] > 0.35f && visible[(int)Joint.RightWrist] > 0.35f;
            if (!sure)
            {
                // the camera has lost the arms: hold the wings a moment, then let them level
                if (_seen < 0 || at - _seen > 0.35) Sure = Mathf.Max(0f, Sure - dt * 3f);
                float keep = Mathf.Exp(-dt * 3f);
                if (Sure < 0.99f) { Roll *= keep; Climb *= keep; }
                return;
            }
            _seen = at;
            Sure = Mathf.Min(1f, Sure + dt * 8f);

            // both wrists far below and close together: hanging (stretched out low, they are a dive)
            float ly = (lw.y - s.y) / torso, ry = (rw.y - s.y) / torso, wide = Mathf.Abs(rw.x - lw.x) / torso;
            float limit = Resting ? RestBelow - 0.10f : RestBelow;
            bool hang = ly < -limit && ry < -limit && wide < RestWide;
            Resting = hang;
            Rested = hang ? Rested + dt : 0f;

            // the line between the wrists: hands close together would make it jump, so they count as a little apart at least
            float line = Mathf.Atan2(lw.y - rw.y, Mathf.Max(Mathf.Abs(rw.x - lw.x), torso * 0.55f)) * Mathf.Rad2Deg;
            _last[2] = _last[1]; _last[1] = _last[0]; _last[0] = new Vector2(line, (ly + ry) * 0.5f);
            _count = Mathf.Min(_count + 1, 3);
            float roll = _last[0].x, high = _last[0].y;
            if (_count == 3)
            {
                // (what an arm does in a picture: some 13 degrees more or less than the picture before)
                if (Mathf.Abs(roll - (2f * _last[1].x - _last[2].x)) > 13f && Mathf.Abs(roll - _last[1].x) > 8f) roll = Middle(_last[0].x, _last[1].x, _last[2].x);
                if (Mathf.Abs(high - (2f * _last[1].y - _last[2].y)) > 0.35f && Mathf.Abs(high - _last[1].y) > 0.2f) high = Middle(_last[0].y, _last[1].y, _last[2].y);
            }

            float wantRoll = hang ? 0f : Beyond(roll, RollDead, RollFull), wantClimb = hang ? 0f : high > Level ? Beyond(high - Level, ClimbDead, ClimbFull) : Beyond(high - Level, ClimbDead, DiveFull);
            float k = 1f - Mathf.Exp(-dt / 0.045f);
            Roll += (wantRoll - Roll) * k;
            Climb += (wantClimb - Climb) * (1f - Mathf.Exp(-dt / 0.07f));

            // flung over from one side to the other within a third of a second
            int full = roll > 25f ? 1 : roll < -25f ? -1 : 0;
            if (full != 0)
            {
                if (_full == -full && at - _wasFull < 0.36 && at - _flungAt > 1.2) { _fling = full; _flungAt = at; }
                _full = full;
                _wasFull = at;
            }
        }

        /// <summary>Somebody else stands there, or nobody.</summary>
        public void Forget()
        {
            Roll = Climb = Sure = Rested = 0f;
            Resting = true;
            _count = _fling = _full = 0;
            _at = _seen = _wasFull = -1;
        }

        static float Middle(float a, float b, float c) => Mathf.Max(Mathf.Min(a, b), Mathf.Min(Mathf.Max(a, b), c));
        static float Beyond(float v, float dead, float full) => Mathf.Sign(v) * Mathf.Clamp01((Mathf.Abs(v) - dead) / (full - dead));
    }
}
