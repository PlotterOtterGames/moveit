using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Volley
{
    /// <summary>
    /// The player's own arms on the person they play (2026-12-25): their wrists from their shoulders, in torso lengths, as the camera sees them, on the camera's own clock
    /// (<see cref="HandInterpolator"/>, as Boks!'s gloves), put onto the figure's arms. The camera sees a front view: how far a hand is ahead is what's missing of the arm's
    /// length. It is the only mirror the game needs: whoever raises both hands sees them go up.
    /// </summary>
    public sealed class VolleyArms
    {
        /// <summary>An arm with its hand is this many torso lengths long; the figure's (m).</summary>
        const float Whole = 1.16f, Figure = VolleyFigure.Upper + VolleyFigure.Fore;
        readonly HandInterpolator _left = New(), _right = New();
        double _sample;
        float _seen = -10f;
        static HandInterpolator New() => new HandInterpolator(1f, 4f, 2f) { Margin = 0.5f, MaxExtrapolation = 0.08f, AheadUnit = 1f };

        /// <summary>The wrists in the figure's own frame (m), this frame.</summary>
        public Vector3 L { get; private set; }
        public Vector3 R { get; private set; }
        /// <summary>The camera sees them (0..1: it comes and goes gently).</summary>
        public float Sure { get; private set; }

        public void Reset() { _left.Reset(); _right.Reset(); _sample = 0; Sure = 0f; }

        /// <summary>A new sample of the body, if there is one.</summary>
        public void Read(Body body)
        {
            if (body == null || !body.IsTracking || body.SampleTime == _sample) return;
            _sample = body.SampleTime;
            var raw = body.Raw;
            float torso = body.FastTorsoLength;
            if (torso < 1e-4f) return;
            var mid = ((Vector2)raw[(int)Joint.LeftShoulder] + (Vector2)raw[(int)Joint.RightShoulder]) * 0.5f;
            double now = Time.unscaledTimeAsDouble;
            void One(HandInterpolator h, Joint wrist)
            {
                if (body.Visibility[(int)wrist] < 0.3f) return;
                h.Sample(body.SampleTime, ((Vector2)raw[(int)wrist] - mid) / torso, true, now);
            }
            // (a picture like a mirror's: the player's right hand on the right)
            One(_left, Joint.LeftWrist);
            One(_right, Joint.RightWrist);
            _seen = Time.unscaledTime;
        }

        public void Step(float dt)
        {
            bool there = _left.HasSample && _right.HasSample && Time.unscaledTime - _seen < 0.4f;
            Sure = Mathf.MoveTowards(Sure, there ? 1f : 0f, dt * (there ? 5f : 3f));
            if (!_left.HasSample || !_right.HasSample) return;
            double now = Time.unscaledTimeAsDouble;
            Vector3 a = _left.Evaluate(now, dt, out _), b = _right.Evaluate(now, dt, out _);
            // (whichever way round the picture is: the hands don't cross over on the figure for good)
            L = Own(a, -1);
            R = Own(b, 1);
        }

        static Vector3 Own(Vector2 hand, int side)
        {
            const float scale = Figure / Whole;
            var shoulder = new Vector2(side * VolleyFigure.ShoulderOut, 0f);
            var d = hand * scale - shoulder;
            float r = d.magnitude;
            if (r > Figure) d *= Figure / r;
            float ahead = Mathf.Sqrt(Mathf.Max(0f, Figure * Figure * 0.88f - Mathf.Min(r, Figure) * Mathf.Min(r, Figure)));
            // (hanging arms hang: they're only shorter in the picture than they are)
            ahead *= Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(-0.36f, -0.20f, d.y));
            return new Vector3(shoulder.x + d.x, VolleyFigure.ShoulderUp + d.y, 0.02f + ahead * 0.92f);
        }
    }
}
