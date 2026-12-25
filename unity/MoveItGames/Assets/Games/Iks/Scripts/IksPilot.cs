using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Iks
{
    /// <summary>
    /// A simulated player: sees the paint as it dries, takes a moment to understand it, moves no faster than a person into a way that works (or one it thinks works), and never stands quite
    /// where it meant to. For the balance tests, the pictures of the tests, and PerfLab's autoplay.
    /// </summary>
    public sealed class IksPilot
    {
        /// <summary>From the last stroke to knowing what to do, and the time a whole change of the body takes (s); how far off it stands (parts of an angle's ten degrees); how often it goes wrong; how it
        /// reaches for the Os.</summary>
        public float Thinks = 0.5f, Moves = 0.7f, Off = 0.5f, Wrong = 0.04f, Reaches = 0.95f;
        readonly System.Random _r;
        Page _page;
        Stance _to, _from;
        float _begins;
        public Stance Now = Stance.Rest;
        public readonly Build Build;

        public IksPilot(int seed, Build build = null)
        {
            _r = new System.Random(seed);
            Build = build ?? new Build();
        }

        public static IksPilot Perfect(int seed) => new IksPilot(seed) { Thinks = 0.25f, Moves = 0.5f, Off = 0.15f, Wrong = 0f, Reaches = 1f };
        public static IksPilot Good(int seed) => new IksPilot(seed) { Thinks = 0.5f, Moves = 0.7f, Off = 0.5f, Wrong = 0.03f, Reaches = 0.95f };
        public static IksPilot Child(int seed) => new IksPilot(seed, Build.Child) { Thinks = 0.85f, Moves = 0.9f, Off = 1.0f, Wrong = 0.10f, Reaches = 0.8f };
        public static IksPilot SmallChild(int seed) => new IksPilot(seed, Build.Child) { Thinks = 1.2f, Moves = 1.1f, Off = 1.5f, Wrong = 0.22f, Reaches = 0.6f };
        public static IksPilot Still(int seed) => new IksPilot(seed) { Wrong = 2f };

        float Noise() => (float)(_r.NextDouble() + _r.NextDouble() + _r.NextDouble() - 1.5) * 1.15f;   // (about a bell, most within 1)

        /// <summary>One step. <paramref name="at"/>: seconds since the page began; <paramref name="shown"/>: the photo is looked at (one stands easy again).</summary>
        public void Step(Page page, int player, float at, bool shown, float dt)
        {
            if (page != _page)
            {
                _page = page;
                _from = Now;
                _begins = float.MaxValue;
                if (page != null && Wrong < 1f)
                {
                    var w = page.Way[player];
                    bool wrong = _r.NextDouble() < Wrong;
                    if (wrong) { w = Stance.Rest; w.X = page.Way[player].X * 0.5f; }
                    if (_r.NextDouble() > Reaches) { w.ArmL *= 0.6f; w.ArmR *= 0.6f; }
                    float d = 7f * Off;
                    w.ArmL += Noise() * d; w.ArmR += Noise() * d; w.BendL += Noise() * d; w.BendR += Noise() * d;
                    w.Lean += Noise() * d * 0.4f;
                    w.X += Noise() * 0.10f * Off;
                    w.Crouch = Mathf.Clamp01(w.Crouch + Noise() * 0.10f * Off);
                    _to = w;
                    _begins = Mathf.Max(0.3f, page.Done[player] - 0.35f) + Thinks * (0.8f + 0.4f * (float)_r.NextDouble());
                    if (w.Air > 0f) { _to.Air = 0f; _jump = page.Flash + Noise() * 0.07f * Off; _air = w.Air; }
                    else _air = 0f;
                }
            }
            if (page == null || Wrong >= 1f) return;
            if (shown)
            {
                var rest = Stance.Rest;
                rest.X = Now.X;
                Now = Stance.Lerp(Now, rest, 1f - Mathf.Exp(-dt / 0.25f));
                _from = Now;
                return;
            }
            float k = Mathf.Clamp01((at - _begins) / Moves);
            Now = Stance.Lerp(_from, _to, k * k * (3f - 2f * k));
            if (_air > 0f)   // up 0.2 s, down 0.2 s round the flash
            {
                float j = (at - _jump) / 0.24f;
                Now.Air = Mathf.Abs(j) < 1f ? _air * (1f - j * j) : 0f;
            }
        }
        float _jump, _air;

        /// <summary>It stays where it ended up: the next page is made for there.</summary>
        public float Settle()
        {
            float x = Now.X;
            Now.X = 0f;
            _from.X = 0f;
            return x;
        }
    }
}
