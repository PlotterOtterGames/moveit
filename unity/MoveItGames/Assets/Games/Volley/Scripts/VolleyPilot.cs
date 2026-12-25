using System;
using UnityEngine;

namespace MoveIt.Games.Volley
{
    /// <summary>Plays a slot by itself: the title's match, PerfLab's autoplay, tests. It takes the pose a ball wants a little before it comes and swings when it's up, reads
    /// their hitter (mostly right), all of it told to the rules as the camera would.</summary>
    public sealed class VolleyPilot
    {
        readonly int _slot;
        readonly System.Random _rng;
        double _contact = double.NaN, _hitAt, _threat = double.NaN;
        float _speed, _lead;
        bool _swung, _reads, _misses;
        /// <summary>How often it lets a ball go by.</summary>
        public float Miss = 0.05f;
        /// <summary>How often it reads their hitter right.</summary>
        public float Skill = 0.8f;

        public VolleyPilot(int slot, int seed) { _slot = slot; _rng = new System.Random(seed); }
        float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        public void Step(VolleyMatch m)
        {
            double now = m.Time;
            var t = m.Coming;
            if (t.Active && t.Defender == _slot)
            {
                if (Math.Abs(t.HitTime - _threat) > 1e-6 || double.IsNaN(_threat)) { _threat = t.HitTime; _reads = _rng.NextDouble() < Skill; }
                bool smash = t.Kind == Attack.None ? _reads : (t.Kind == Attack.Smash) == _reads;
                if (now > t.HitTime - 0.62) m.See(_slot, smash ? Move.Set : Move.Bump, now);
            }
            var c = m.Next;
            if (c.Active && c.Player != null && c.Player.Controller == _slot && !t.Active)
            {
                if (double.IsNaN(_contact) || Math.Abs(c.Time - _contact) > 1e-6)
                {
                    _contact = c.Time;
                    _hitAt = c.Time + R(-0.10f, 0.05f);
                    _speed = R(4.2f, 9f);
                    _lead = R(0.42f, 0.62f);
                    _swung = false;
                    _misses = c.Number != 0 && _rng.NextDouble() < Miss;
                }
                if (_misses) { }
                else if (c.Number is 0 or 3)
                {
                    if (!_swung && now >= _hitAt) { _swung = true; m.See(_slot, Move.Hit, now, _speed, new Vector2(R(-0.7f, 0.7f), -0.8f).normalized); }
                }
                else if (now > c.Time - _lead) m.See(_slot, c.Number == 1 ? Move.Bump : Move.Set, now);
            }
            m.SawUntil(_slot, now);
        }
    }
}
