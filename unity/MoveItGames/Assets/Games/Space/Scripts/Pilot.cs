using UnityEngine;

namespace MoveIt.Games.Space
{
    /// <summary>
    /// Somebody who explores by himself: for films, for measuring (PerfLab autoplay=1) and for the tests. The curious one runs about on a planet, then flies to something that caught his eye, any of them; the held
    /// one only holds his arms out; the aimless one is a small child: now this, now that.
    /// </summary>
    public sealed class Pilot
    {
        public enum Kind { Curious, Held, Aimless }
        public readonly Kind Who;
        /// <summary>How long he runs about on a planet he has just found (s).</summary>
        public float Stays = 7f;
        /// <summary>He wants to see another star now, whatever is left here.</summary>
        public bool Far;
        readonly System.Random _rng;
        readonly float _late, _sloppy;
        float _next, _t, _stay, _here, _jump, _wander;
        int _was = -1, _goal = -1, _door = -1;
        bool _star;
        Voyage _in;
        Moves _m;

        public Pilot(Kind who, float late, float sloppy, int seed) { Who = who; _late = late; _sloppy = sloppy; _rng = new System.Random(seed); }

        float R() => (float)_rng.NextDouble();
        float N() => (R() * 2f - 1f) * _sloppy;

        /// <summary>How far to a side a place is from where one looks (radians, + right), seen from above one's own head.</summary>
        public static float Side(Vector3 up, Vector3 ahead, Vector3 to)
        {
            var flat = to - up * Vector3.Dot(to, up);
            return flat.sqrMagnitude < 1e-8f ? 0f : Mathf.Atan2(Vector3.Dot(Vector3.Cross(up, ahead), flat), Vector3.Dot(ahead, flat));
        }

        public Moves Step(float dt, Voyage v)
        {
            if (v != _in) { _in = v; _was = _goal = _door = -1; }
            _t += dt;
            _here += dt;
            _m.Jump = false;
            if (v.Place == Place.Planet && v.Here != _was) { _was = v.Here; _here = 0f; _stay = Stays * (0.6f + 0.8f * R()); _star = R() < 0.6f && Tells(v); _goal = _door = -1; }
            if (_t < _next) return _m;
            float since = _late * (0.6f + 0.8f * R());
            _next = _t + since;
            if (Who == Kind.Held) return _m = new Moves { Wings = true, Roll = N(), Climb = N() };
            if (Who == Kind.Aimless)
            {
                _next = _t + 0.7f + 3f * R();
                float what = R();
                return _m = what < 0.5f ? new Moves { Wings = true, Roll = R() * 2f - 1f, Climb = R() * 1.6f - 0.6f } : what < 0.85f ? new Moves { Run = 0.4f + 0.6f * R(), Turn = R() * 2f - 1f, Jump = R() < 0.3f } : default;
            }
            _m = default;
            if (v.Place is Place.Launch or Place.Warp) return _m;
            if (v.Place == Place.Space)
            {
                Choose(v);
                if (_goal < 0) return _m = Steer(v, _door >= 0 ? v.Doors[_door].way : -v.At, true);
                var to = v.Stops[_goal];
                bool near = (to.At - v.At).magnitude < to.Radius + to.Planet.Reach + 14f;
                return _m = Steer(v, to.At - v.At, !near);
            }
            var h = v.Him;
            var s = v.Stop;
            if (!s.Found) return _m;
            if (_here < _stay || _star && s.HasStar && s.StarFor > 0f && _here < _stay + 14f)
            {
                // he runs about; if he comes upon a launch star he may take it
                if (_star && s.HasStar && s.StarFor > 0f) return _m = To(v, s.StarUp, N());
                _wander = Mathf.Clamp(_wander + (R() * 2f - 1f) * 0.35f, -0.5f, 0.5f);
                _jump -= since;
                bool leap = _jump < 0f && h.Going == Going.Foot;
                if (leap) _jump = 3f + 3f * R();
                return _m = new Moves { Run = _here > 0.7f ? 1f : 0f, Turn = _wander, Jump = leap };
            }
            Choose(v);
            var way = _goal >= 0 ? v.Stops[_goal].At - v.At : _door >= 0 ? v.Doors[_door].way : v.Up;
            return _m = new Moves { Wings = true, Climb = Mathf.Clamp(0.95f + N(), -1f, 1f), Roll = Mathf.Clamp(Side(v.Up, v.Ahead, way) * 0.8f + N(), -1f, 1f) };
        }

        /// <summary>On foot to a place on this planet: slower where he has to turn much.</summary>
        public static Moves To(Voyage v, Vector3 up, float off)
        {
            float turn = Mathf.Clamp(Side(v.Him.Up, v.Him.Ahead, up - v.Him.Up) * 1.8f + off, -1f, 1f);
            return new Moves { Run = 1f - 0.75f * Mathf.Abs(turn), Turn = turn };
        }

        /// <summary>A launch star here leads somewhere he hasn't been.</summary>
        static bool Tells(Voyage v) => v.Stop.Out >= 0 || v.Stop.Leads >= 0 && !v.Stops[v.Stop.Leads].Found;

        Moves Steer(Voyage v, Vector3 way, bool wings)
        {
            way = way.normalized;
            float side = Side(v.Up, v.Ahead, way), slope = Mathf.Asin(Mathf.Clamp(way.y, -1f, 1f));
            return new Moves { Wings = wings, Roll = Mathf.Clamp(side * 1.5f + N(), -1f, 1f), Climb = Mathf.Clamp(slope / 0.95f + N(), -1f, 1f) };
        }

        /// <summary>What caught his eye: any planet he hasn't found, a near one and one before him sooner; none left: another star.</summary>
        void Choose(Voyage v)
        {
            if (_goal >= 0 && !v.Stops[_goal].Found || _goal < 0 && _door >= 0) return;
            _goal = _door = -1;
            float best = 0f;
            for (int i = 0; i < v.Stops.Count; i++)
            {
                if (v.Stops[i].Found || Far) continue;
                var to = v.Stops[i].At - v.At;
                float much = R() * (1.3f + Vector3.Dot(to.normalized, v.Ahead)) / (to.magnitude + 120f);
                if (much > best) { best = much; _goal = i; }
            }
            if (_goal >= 0) return;
            for (int i = 0; i < v.Doors.Count; i++)
            {
                float much = R() + (v.Doors[i].whole ? 0f : 1f);
                if (much > best) { best = much; _door = i; }
            }
        }
    }
}
