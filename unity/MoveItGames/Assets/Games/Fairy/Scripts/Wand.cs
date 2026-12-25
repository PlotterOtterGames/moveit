using System.Collections.Generic;
using MoveIt.Motion;
using UnityEngine;

namespace MoveIt.Games.Fairy
{
    /// <summary>
    /// The star wand in a player's hand: whichever hand is up and moves holds it, and it is where that hand is.
    /// <list type="bullet">
    /// <item><b>As quick as the hand</b>: until 2026-12-24 it was drawn 120-130 ms behind it (a camera picture waited for, then smoothed), and a
    /// slow hand 150-170; measured on the user's own hands with tools/motion/wand_bench it is 70-80 now and 100-120, and a hand held still moves
    /// it less than before (a rope of <see cref="Rope"/> pixels: it's pulled, it doesn't tremble along).</item>
    /// <item><b>The same all round</b>: <see cref="PxPerTorso"/> pixels a torso length across and up and down, round the shoulders. The old one
    /// stretched the reach of an arm over the whole screen, 768 across and 654 up: a ring in the air was an egg, and every tremble bigger.</item>
    /// <item><b>What it draws</b> is read from the camera's own samples of both hands, not from the drawn wand (<see cref="SignReader"/>).</item>
    /// </list>
    /// No engine: tested on simulated hands.
    /// </summary>
    public sealed class Wand
    {
        public const float PxPerTorso = 560f, Height = 1080f, ShouldersAt = 500f;
        /// <summary>Its middle sits this far toward the hand's own side (torso lengths): an arm reaches out farther than across.</summary>
        const float Outward = 0.32f;
        const float Rope = 4f, Sure = 0.6f;
        /// <summary>A hand holds it from this high over the shoulders' middle (torso lengths: under it), and lets go under the other.</summary>
        const float RaiseAt = -0.66f, DropAt = -0.82f;
        /// <summary>Seconds an unseen hand keeps it.</summary>
        const float Keeps = 0.45f;

        public bool Held { get; private set; }
        /// <summary>0 the left hand, 1 the right.</summary>
        public int Hand { get; private set; } = 1;
        /// <summary>The clock's heart on a screen 1080 high and <see cref="Width"/> wide (y down).</summary>
        public Vector2 At { get; private set; }
        public Vector2 Velocity { get; private set; }
        public float Width = 1920f;
        /// <summary>Where on the screen its player stands (0 .. 1): half way; two players each their own side.</summary>
        public float Middle = 0.5f;
        /// <summary>Both hands over the head.</summary>
        public bool BothUp { get; private set; }
        /// <summary>The signs worn now (bits).</summary>
        public int Wanted { set { _reader[0].Wanted = _reader[1].Wanted = value; } }
        /// <summary>The hand draws something now.</summary>
        public bool Drawing => Held && _reader[Hand].Drawing;

        readonly HandInterpolator[] _track = new HandInterpolator[2];
        readonly CursorRope[] _rope = { new CursorRope(Rope), new CursorRope(Rope) };
        readonly SignReader[] _reader = { new SignReader(), new SignReader() };
        readonly bool[] _up = new bool[2];
        readonly double[] _seen = { -9, -9 };
        readonly Vector2[] _last = new Vector2[2];
        readonly float[] _busy = new float[2];
        double _lastT;
        int _both, _notBoth;
        bool _shown;

        public Wand()
        {
            for (int k = 0; k < 2; k++) _track[k] = new HandInterpolator(2f, 6f, 3f) { Margin = 0f, MaxExtrapolation = 0.05f };
        }

        public void Reset()
        {
            for (int k = 0; k < 2; k++)
            {
                _track[k].Reset();
                _rope[k].Reset();
                _reader[k].Reset();
                _up[k] = false;
                _seen[k] = -9;
                _busy[k] = 0f;
            }
            _lastT = 0;
            _both = _notBoth = 0;
            Held = BothUp = _shown = false;
        }

        /// <summary>A hand's place round the shoulders (torso lengths, y up) on the screen.</summary>
        public Vector2 ToScreen(int hand, Vector2 p) =>
            new Vector2(Width * Middle + (p.x - (hand == 1 ? Outward : -Outward)) * PxPerTorso, ShouldersAt - p.y * PxPerTorso);

        /// <summary>
        /// A camera sample of both hands round the shoulders' middle (torso lengths, x to the screen's right, y up), how sure it is of each, and how high the
        /// nose is; taken at <paramref name="time"/> (the camera's clock), come in at <paramref name="now"/> (the game's). Adds the signs it finished.
        /// </summary>
        public void Sample(double time, double now, Vector2 left, float sureLeft, Vector2 right, float sureRight, float nose, List<(int hand, SignRead read)> reads)
        {
            if (time <= _lastT) return;
            float dt = _lastT > 0 ? Mathf.Min(0.2f, (float)(time - _lastT)) : 0.033f;
            _lastT = time;
            Feed(0, left, sureLeft, time, now, dt, reads);
            Feed(1, right, sureRight, time, now, dt, reads);
            // both arms up: two samples running (three without, to end)
            float over = Mathf.Max(0.45f, nose + 0.05f);
            bool both = sureLeft >= 0.3f && sureRight >= 0.3f && left.y > over && right.y > over;
            _both = both ? _both + 1 : 0;
            _notBoth = both ? 0 : _notBoth + 1;
            if (_both >= 3) BothUp = true;
            else if (_notBoth >= 3) BothUp = false;
        }

        void Feed(int k, Vector2 p, float sure, double time, double now, float dt, List<(int, SignRead)> reads)
        {
            if (sure < Sure) return;                        // (skipped: the wand glides on, and is gone after a moment)
            bool fresh = now - _seen[k] > Keeps;
            _seen[k] = now;
            _up[k] = p.y > (_up[k] ? DropAt : RaiseAt);
            if (fresh) { _track[k].Reset(); _rope[k].Reset(); _busy[k] = 0f; }
            else _busy[k] = Mathf.Lerp(_busy[k], Vector2.Distance(p, _last[k]) / Mathf.Max(0.01f, dt), 0.25f);
            _last[k] = p;
            _track[k].Sample(time, p, false, now);
            if (!_up[k])
            {
                _reader[k].Reset();
                return;
            }
            if (_reader[k].Sample(time, p, out var read)) reads?.Add((k, read));
        }

        /// <summary>Every frame.</summary>
        public void Update(double now, float dt)
        {
            for (int k = 0; k < 2; k++)
            {
                if (now - _seen[k] <= Keeps) continue;
                _up[k] = false;
                _busy[k] = 0f;
            }
            // the other hand takes it when this one drops, or rests while the other is busy
            int o = 1 - Hand;
            if (_up[o] && (!_up[Hand] || !_reader[Hand].Drawing && _busy[o] > 1.1f && _busy[o] > 2.5f * _busy[Hand])) { Hand = o; _shown = false; }
            Held = _up[Hand] && _track[Hand].HasSample;
            for (int k = 0; k < 2; k++)
            {
                if (!_track[k].HasSample) continue;
                var p = _rope[k].Follow(ToScreen(k, _track[k].Evaluate(now, dt, out _)));
                if (k != Hand || !Held) continue;
                p = new Vector2(Mathf.Clamp(p.x, 20f, Width - 20f), Mathf.Clamp(p.y, 20f, Height - 20f));
                Velocity = _shown && dt > 0f ? Vector2.Lerp(Velocity, (p - At) / dt, 0.4f) : Vector2.zero;
                At = p;
                _shown = true;
            }
            if (Held) return;
            _shown = false;
            Velocity = Vector2.zero;
        }
    }
}
