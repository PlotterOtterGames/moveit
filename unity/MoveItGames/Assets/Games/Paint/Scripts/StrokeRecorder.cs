using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Paint
{
    /// <summary>What a new cursor point did to the stroke (see <see cref="StrokeRecorder.Add"/>).</summary>
    public enum StrokeEvent
    {
        None,
        /// <summary>The hand rested: the stroke is finished and should settle (its points end where the rest began).</summary>
        Paused,
        /// <summary>The hand moved on from a rest: a new stroke begins where it rested (joined to the last one).</summary>
        Resumed,
    }

    /// <summary>
    /// One hand's stroke in Pikturo!'s stroke mode, while the brush is down (the pen rules, <see cref="PaintPen"/>,
    /// decide that): the cursor's points, cut into strokes at rests (the hand staying within <see cref="PauseRadius"/>
    /// for <see cref="PauseSeconds"/>: that stroke is finished and settles, and moving on starts the next one from the
    /// rest, so a house drawn without lowering the arm is still one joined line of separate, cleaned strokes), and the
    /// line shown while it is drawn (<see cref="Live"/>: the tip right at the hand, the line healing behind it).
    ///
    /// Engine-free; positions in HUD pixels, times in seconds, lengths given in torso lengths (<c>unit</c>).
    /// </summary>
    public sealed class StrokeRecorder
    {
        /// <summary>A rest is the hand staying this close (torso lengths)...</summary>
        public float PauseRadius = 0.05f;
        /// <summary>...for this long (seconds).</summary>
        public float PauseSeconds = 0.3f;
        /// <summary>The line drawn heals into its smoothed path over this long behind the tip (seconds).</summary>
        public float HealSeconds = 0.3f;

        /// <summary>The camera's samples come at most this far apart (seconds); a longer gap is a hand it lost for a moment, not one that rests.</summary>
        const float LongestStep = 0.1f;

        /// <summary>A stroke is being drawn.</summary>
        public bool Recording { get; private set; }
        /// <summary>The hand rests after a stroke (the brush still down): moving on begins the next from <see cref="RestPoint"/>.</summary>
        public bool Resting { get; private set; }
        public Vector2 RestPoint { get; private set; }
        /// <summary>This stroke began where the last one rested (they join).</summary>
        public bool FromRest { get; private set; }
        /// <summary>The hand came to rest within this long of the brush going down (seconds): what lies between is the last of its way in, nothing drawn.</summary>
        public const float ArrivingSeconds = 0.15f;
        /// <summary>The rest just reached is the hand arriving (on the TV box 1 stroke in 15 began with a tiny one like that).</summary>
        public bool JustArrived => Resting && !FromRest && _anchorTime - StartTime < ArrivingSeconds;
        /// <summary>HUD pixels drawn in this stroke.</summary>
        public float Length { get; private set; }
        public float StartTime { get; private set; }
        /// <summary>The cursor's points of this stroke (what <see cref="StrokeShaper.Shape"/> cleans).</summary>
        public IReadOnlyList<Vector2> Points => _raw;
        public IReadOnlyList<float> Times => _rawTimes;

        readonly List<Vector2> _raw = new List<Vector2>(512), _even = new List<Vector2>(1024), _smooth = new List<Vector2>(1024);
        readonly List<float> _rawTimes = new List<float>(512), _evenTimes = new List<float>(1024);
        float _unit = 480f, _carry;
        int _finalUpTo;
        Vector2 _anchor;
        float _anchorTime, _lastAdd;
        float[] _kernel;
        int _kernelR = -1;

        /// <summary>The brush went down at <paramref name="at"/> (<paramref name="unit"/> = HUD pixels per torso length).</summary>
        public void Begin(Vector2 at, float time, float unit, bool fromRest = false)
        {
            _unit = unit;
            Recording = true;
            Resting = false;
            FromRest = fromRest;
            StartTime = time;
            Length = 0f;
            _raw.Clear();
            _rawTimes.Clear();
            _even.Clear();
            _evenTimes.Clear();
            _smooth.Clear();
            _carry = 0f;
            _finalUpTo = 0;
            _anchor = at;
            _anchorTime = _lastAdd = time;
            Append(at, time);
        }

        /// <summary>Forgets the stroke and any rest (the brush lifted).</summary>
        public void Clear()
        {
            Recording = Resting = FromRest = false;
            Length = 0f;
            _raw.Clear();
            _rawTimes.Clear();
            _even.Clear();
            _evenTimes.Clear();
            _smooth.Clear();
            _finalUpTo = 0;
        }

        /// <summary>
        /// The cursor is at <paramref name="p"/>. Ends the stroke at a rest, begins the next when the hand moves on from
        /// one. <paramref name="sure"/> false = the camera isn't sure of the hand just now (no new sample for a moment, or
        /// one the camera AI held back: a hand in front of the body, a blur): the cursor stands still because the samples
        /// do, not the hand, so that time doesn't count toward a rest and the point isn't added (the line goes on from
        /// where the hand shows up again). Before 2026-11-21 such a pause of 0.3 s ended the stroke there.
        /// </summary>
        public StrokeEvent Add(Vector2 p, float time, bool sure = true)
        {
            float since = time - _lastAdd;
            _lastAdd = time;
            if (!sure)
            {
                if (Recording) _anchorTime += since;   // the rest's clock stands still
                return StrokeEvent.None;
            }
            if (Recording && since > LongestStep) _anchorTime += since - LongestStep;   // ...as it does while the camera didn't see the hand at all
            float radius = PauseRadius * _unit;
            if (Resting)
            {
                if (Vector2.Distance(p, RestPoint) <= radius) return StrokeEvent.None;
                Begin(RestPoint, time, _unit, fromRest: true);
                Append(p, time);
                _anchor = p;
                _anchorTime = time;
                return StrokeEvent.Resumed;
            }
            if (!Recording) return StrokeEvent.None;
            if (Vector2.Distance(p, _anchor) > radius)
            {
                _anchor = p;
                _anchorTime = time;
            }
            else if (time - _anchorTime >= PauseSeconds)
            {
                // a rest: the stroke ends where the hand came to rest (the jitter while resting isn't part of it)
                TrimFrom(_anchorTime + 1e-4f);
                Recording = false;
                Resting = true;
                RestPoint = _raw.Count > 0 ? _raw[_raw.Count - 1] : _anchor;
                return StrokeEvent.Paused;
            }
            Append(p, time);
            return StrokeEvent.None;
        }

        /// <summary>Takes back the points from <paramref name="time"/> on (the arm dropping as the brush lifted). The
        /// first point always stays.</summary>
        public void TrimFrom(float time)
        {
            int keep = _raw.Count;
            while (keep > 1 && _rawTimes[keep - 1] >= time) keep--;
            if (keep == _raw.Count) return;
            _raw.RemoveRange(keep, _raw.Count - keep);
            _rawTimes.RemoveRange(keep, _rawTimes.Count - keep);
            Length = StrokeShaper.Length(_raw);
            // the evenly spaced points again, from the start
            _even.Clear();
            _evenTimes.Clear();
            _smooth.Clear();
            _finalUpTo = 0;
            _carry = 0f;
            for (int i = 0; i < _raw.Count; i++) AppendEven(i);
        }

        /// <summary>Ends the stroke where it is (the brush lifted): nothing rests.</summary>
        public void End()
        {
            Recording = false;
            Resting = false;
        }

        void Append(Vector2 p, float time)
        {
            if (_raw.Count > 0)
            {
                float d = Vector2.Distance(_raw[_raw.Count - 1], p);
                if (d < 0.25f) return;   // the cursor didn't move
                Length += d;
            }
            _raw.Add(p);
            _rawTimes.Add(time);
            AppendEven(_raw.Count - 1);
        }

        float EvenStep => StrokeShaper.Step * _unit;

        /// <summary>The evenly spaced points (and their times) up to raw point <paramref name="i"/>.</summary>
        void AppendEven(int i)
        {
            float step = EvenStep;
            if (i == 0)
            {
                _even.Add(_raw[0]);
                _evenTimes.Add(_rawTimes[0]);
                _carry = 0f;
                return;
            }
            Vector2 a = _raw[i - 1], b = _raw[i];
            float ta = _rawTimes[i - 1], tb = _rawTimes[i];
            float seg = Vector2.Distance(a, b);
            if (seg <= 1e-6f) return;
            float d = step - _carry;
            while (d <= seg)
            {
                float k = d / seg;
                _even.Add(Vector2.LerpUnclamped(a, b, k));
                _evenTimes.Add(Mathf.LerpUnclamped(ta, tb, k));
                d += step;
            }
            _carry = seg - (d - step);
        }

        /// <summary>
        /// The stroke as it is shown while it is drawn: the evenly spaced points, each blended from where the cursor drew
        /// it toward the smoothed path as it ages (<see cref="HealSeconds"/>), then the cursor's newest point (the tip
        /// is where the hand is). Only the last part of the smoothing is worked out again each time.
        /// </summary>
        public void Live(float now, List<Vector2> output)
        {
            output.Clear();
            if (_raw.Count == 0) return;
            int n = _even.Count;
            float sigmaN = StrokeShaper.Sigma / StrokeShaper.Step;
            int r = Math.Max(1, Math.Min((int)Math.Ceiling(3f * sigmaN), Math.Max(1, n - 1)));
            if (r != _kernelR)
            {
                _kernelR = r;
                _kernel = new float[2 * r + 1];
                for (int j = -r; j <= r; j++) _kernel[j + r] = Mathf.Exp(-0.5f * (j / sigmaN) * (j / sigmaN));
                _finalUpTo = 0;   // the kernel changed: work everything out again
            }
            while (_smooth.Count > _finalUpTo) _smooth.RemoveAt(_smooth.Count - 1);
            Vector2 first = _even[0], last = _even[n - 1];
            for (int i = _smooth.Count; i < n; i++)
            {
                if (n < 3)
                {
                    _smooth.Add(_even[i]);
                    continue;
                }
                Vector2 sum = Vector2.zero;
                float wsum = 0f;
                for (int j = -r; j <= r; j++)
                {
                    int k = i + j;
                    Vector2 q = k < 0 ? 2f * first - _even[Math.Min(-k, n - 1)]
                        : k >= n ? 2f * last - _even[Math.Max(0, 2 * (n - 1) - k)]
                        : _even[k];
                    sum += q * _kernel[j + r];
                    wsum += _kernel[j + r];
                }
                _smooth.Add(i == 0 ? first : i == n - 1 ? last : sum / wsum);
            }
            // a point's smoothing is final once the end is more than the kernel's reach beyond it
            _finalUpTo = Math.Max(0, Math.Min(n, n - 1 - r));
            StrokeShaper.Heal(_even, _evenTimes, _smooth, now, HealSeconds, output);
            Vector2 tip = _raw[_raw.Count - 1];
            if (output.Count == 0 || Vector2.Distance(output[output.Count - 1], tip) > 0.5f) output.Add(tip);
        }
    }
}
