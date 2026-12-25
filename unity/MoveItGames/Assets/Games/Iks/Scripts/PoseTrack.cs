using System;
using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Iks
{
    /// <summary>
    /// Where a body was at the moment a photo was taken. The camera's pictures and the poses the box finds in them come at different times, so a photo is judged on the
    /// poses round its own moment: the samples before and after it, a line through them, the pose model's single jumps left out. The player is judged on exactly
    /// the picture they saw, whatever the camera's delay.
    /// </summary>
    public sealed class PoseTrack
    {
        const int Keep = 24;
        /// <summary>How sure the pose model must be of a joint.</summary>
        public const float SureFrom = 0.5f;

        sealed class Sample
        {
            public double At;
            public readonly Vector2[] J = new Vector2[Skeleton.JointCount];
            public readonly float[] V = new float[Skeleton.JointCount];
            public float Unit;
        }

        readonly List<Sample> _s = new List<Sample>(Keep);

        public double Newest => _s.Count == 0 ? 0 : _s[_s.Count - 1].At;
        public int Count => _s.Count;
        public void Clear() => _s.Clear();

        /// <summary><paramref name="at"/>: the camera's time (seconds) of these joints.</summary>
        public void Add(double at, Vector3[] joints, float[] visibility)
        {
            if (_s.Count > 0 && at <= _s[_s.Count - 1].At) return;
            if (_s.Count > 0 && at - _s[_s.Count - 1].At > 1.0) _s.Clear();
            Sample n;
            if (_s.Count == Keep)
            {
                n = _s[0];
                _s.RemoveAt(0);
            }
            else n = new Sample();
            n.At = at;
            for (int i = 0; i < n.J.Length; i++)
            {
                n.J[i] = joints[i];
                n.V[i] = visibility[i];
            }
            n.Unit = Vector2.Distance((n.J[(int)Joint.LeftShoulder] + n.J[(int)Joint.RightShoulder]) * 0.5f, (n.J[(int)Joint.LeftHip] + n.J[(int)Joint.RightHip]) * 0.5f);
            _s.Add(n);
        }

        readonly float[] _t = new float[Keep], _slopes = new float[Keep * Keep], _at = new float[Keep], _w = new float[Keep];
        readonly Vector2[] _p = new Vector2[Keep];

        /// <summary>The body at a moment. False: the camera has no sample within a tenth of a second of it.</summary>
        public bool At(double when, Figure to)
        {
            to.Unit = 0f;
            for (int i = 0; i < to.Sure.Length; i++) to.Sure[i] = false;
            double nearest = double.MaxValue;
            foreach (var s in _s) nearest = Math.Min(nearest, Math.Abs(s.At - when));
            // (a pose is never carried on into a time the camera hasn't shown)
            if (nearest > 0.1 || _s[0].At > when + 0.035 || Newest < when - 0.035) return false;
            // two players share the camera's AI: ~15 poses a second each, so the window is a little wider then
            float reach = Mathf.Max(0.105f, 2.2f * Gap(when));
            for (int j = 0; j < Skeleton.JointCount; j++)
            {
                int n = 0;
                float closest = float.MaxValue;
                foreach (var s in _s)
                {
                    float t = (float)(s.At - when);
                    if (Mathf.Abs(t) > reach || s.V[j] < 0.4f || n == Keep) continue;
                    if (s.V[j] >= SureFrom) closest = Mathf.Min(closest, Mathf.Abs(t));
                    _t[n] = t;
                    _p[n++] = s.J[j];
                }
                if (n == 0 || closest > 0.09f) continue;
                to.J[j] = new Vector2(Fit(n, 0), Fit(n, 1));
                to.Sure[j] = true;
            }
            to.Unit = Vector2.Distance(to.Shoulders, to.Hips);
            if (!to.Whole) return false;
            // the torso's length changes slowly: the median of the last ones (a body bent to the camera looks shorter for a moment)
            int m = 0;
            foreach (var s in _s) _at[m++] = s.Unit;
            Array.Sort(_at, 0, m);
            to.Unit = Mathf.Max(to.Unit, _at[m / 2]);
            return true;
        }

        float Gap(double when)
        {
            float best = 0.034f;
            for (int i = 1; i < _s.Count; i++)
                if (_s[i].At >= when - 0.1 && _s[i - 1].At <= when + 0.1) best = Mathf.Max(best, (float)(_s[i].At - _s[i - 1].At));
            return Mathf.Min(best, 0.12f);
        }

        /// <summary>One coordinate at time 0: the middle slope of all pairs, the middle place along it, then the samples near that by how near in time they are.</summary>
        float Fit(int n, int c)
        {
            float V(int i) => c == 0 ? _p[i].x : _p[i].y;
            if (n == 1) return V(0);
            int k = 0;
            for (int a = 0; a < n; a++)
                for (int b = a + 1; b < n; b++)
                    if (_t[b] - _t[a] > 1e-4f) _slopes[k++] = (V(b) - V(a)) / (_t[b] - _t[a]);
            float slope = 0f;
            if (k > 0)
            {
                Array.Sort(_slopes, 0, k);
                slope = k % 2 == 1 ? _slopes[k / 2] : (_slopes[k / 2 - 1] + _slopes[k / 2]) * 0.5f;
            }
            for (int i = 0; i < n; i++) _w[i] = V(i) - slope * _t[i];
            Array.Copy(_w, _at, n);
            Array.Sort(_at, 0, n);
            float mid = n % 2 == 1 ? _at[n / 2] : (_at[n / 2 - 1] + _at[n / 2]) * 0.5f;
            float sum = 0f, all = 0f;
            for (int i = 0; i < n; i++)
            {
                if (Mathf.Abs(_w[i] - mid) > 0.03f) continue;       // (3 % of the picture's height: a jump, not a move)
                float w = Mathf.Exp(-_t[i] * _t[i] / (2f * 0.035f * 0.035f)) + 1e-4f;
                sum += w * _w[i];
                all += w;
            }
            return all > 0f ? sum / all : mid;
        }

        /// <summary>The moment between two when the feet (or, unseen, the hips) were highest: a jump's best picture.</summary>
        public double Highest(double from, double to)
        {
            double best = from;
            float top = float.MinValue;
            foreach (var s in _s)
            {
                if (s.At < from - 0.001 || s.At > to + 0.001) continue;
                float y = s.V[(int)Joint.LeftAnkle] >= 0.4f && s.V[(int)Joint.RightAnkle] >= 0.4f
                    ? Mathf.Min(s.J[(int)Joint.LeftAnkle].y, s.J[(int)Joint.RightAnkle].y)
                    : (s.J[(int)Joint.LeftHip].y + s.J[(int)Joint.RightHip].y) * 0.5f;
                if (y <= top) continue;
                top = y;
                best = s.At;
            }
            return best;
        }
    }
}
