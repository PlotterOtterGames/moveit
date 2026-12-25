using UnityEngine;

namespace MoveIt.Games.Tennis
{
    /// <summary>
    /// Which side a player holds their racket hand on while the ball comes (<see cref="TennisMatch.HandSide"/>): drawn back to the racket's side for a forehand,
    /// across the body for a backhand (left to right for a right-hander), or in front: no wish. A hand nearly still says it, or one still being drawn out
    /// that way (one coming back in is swinging), two samples in a row; it is kept until the hand clearly goes elsewhere. In torso lengths from the shoulders' middle, on the
    /// player's mirrored screen. Pure logic: tests feed it samples.
    /// </summary>
    public sealed class HandSide
    {
        /// <summary>Out on the racket's side from here; across the body from here (measured toward the racket's side: a right hand's way right).</summary>
        public float Out = 0.6f, Across = -0.05f;
        /// <summary>A side once taken is given up only this much nearer the middle.</summary>
        public float Keep = 0.15f;
        /// <summary>A hand faster than this (torso lengths a second) says nothing, but going outward it does up to
        /// <see cref="Drawing"/> (faster is a stroke going through).</summary>
        public float Calm = 1.6f, Drawing = 4.5f;
        public float MinVisibility = 0.5f;

        /// <summary>+1 = the player's right, -1 = their left, 0 = no wish.</summary>
        public int Side { get; private set; }

        Vector2 _last;
        double _lastTime = double.NegativeInfinity;
        int _candidate, _count;

        public void Reset()
        {
            Side = _candidate = _count = 0;
            _lastTime = double.NegativeInfinity;
        }

        /// <summary>One camera sample of the racket hand; returns <see cref="Side"/>.</summary>
        public int Update(double time, Vector2 hand, float visibility, bool rightHanded)
        {
            if (visibility < MinVisibility || time - _lastTime < 0.012) return Side;
            float seconds = (float)(time - _lastTime);
            float speed = (hand - _last).magnitude / seconds, sideways = hand.x - _last.x;
            _last = hand;
            _lastTime = time;
            int racket = rightHanded ? 1 : -1;
            float x = hand.x * racket;
            int now = x >= Out - (Side == racket ? Keep : 0f) ? racket : x <= Across + (Side == -racket ? Keep : 0f) ? -racket : 0;
            if (seconds > 0.3f || !(speed < Calm || (speed < Drawing && now != 0 && sideways * now > 0f)))
            {
                _count = 0;
                return Side;
            }
            _count = now == _candidate ? _count + 1 : 1;
            _candidate = now;
            if (_count >= 2) Side = now;
            return Side;
        }
    }
}
