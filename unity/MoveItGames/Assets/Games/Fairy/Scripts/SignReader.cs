using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Fairy
{
    /// <summary>What a shadow wears and the player swishes in the air.</summary>
    public enum Sign { Dash, Bar, Vee, Roof, Ring, Bolt }

    /// <summary>A sign read from a hand: where it was drawn (the stroke's own points, in the reader's units).</summary>
    public struct SignRead
    {
        public Sign Sign;
        /// <summary>One of the signs somebody wears now.</summary>
        public bool Wanted;
        public Vector2[] Points;
        public double Time;
    }

    /// <summary>
    /// Reads signs out of a hand that never stops: no button, no "start" and "stop". The hand's own camera samples come in
    /// torso lengths round the shoulders (x to the right, y up), so a child's small swish and a grown-up's big one are the
    /// same.
    /// <list type="bullet">
    /// <item><b>A stroke</b> begins as the hand leaves where it rested and ends as it slows down. A corner is a slowing down
    /// as well, so a piece that is no sign yet waits <see cref="Join"/> seconds for the next one: a V drawn in two halves
    /// is a V.</item>
    /// <item><b>Early</b>: a straight swish counts as it slows down or turns back, a V once its second half is nearly as
    /// high as its first, a ring once it has nearly closed. What follows of that move is let go.</item>
    /// <item><b>In the player's favour</b>: only signs somebody wears now (<see cref="Wanted"/>) are looked for first, and
    /// with wider limits when nothing else it could be is worn. A run-up or a tail is cut off. What is no sign costs
    /// nothing.</item>
    /// </list>
    /// No engine: tested on simulated hands (SignReaderTests) and on the user's own recorded ones (tools/motion/sign_bench).
    /// </summary>
    public sealed class SignReader
    {
        /// <summary>The signs worn now, as bits (1 &lt;&lt; sign).</summary>
        public int Wanted = 63;
        /// <summary>Torso lengths: the shortest line, the smallest V or ring, how far a hand leaves its rest before it draws.</summary>
        public float LineLeast = 0.34f, ShapeLeast = 0.24f, Leave = 0.10f;
        /// <summary>Torso lengths a second: under this a hand rests; and the share of the stroke's quickest under which it has slowed down.</summary>
        public float Rest = 0.55f, Slow = 0.30f, SlowEarly = 0.55f;
        /// <summary>Seconds a piece that is no sign waits for the next one.</summary>
        public float Join = 0.42f;
        /// <summary>Degrees a line may lean: when something else is worn that it could be, and when not.</summary>
        public float Lean = 24f, LeanAlone = 38f;

        public bool Drawing { get; private set; }
        /// <summary>The stroke being drawn (with the pieces waiting before it).</summary>
        public IReadOnlyList<Vector2> Stroke => _p;

        readonly List<Vector2> _p = new List<Vector2>(128);
        readonly List<double> _t = new List<double>(128);
        readonly List<Vector2> _w = new List<Vector2>(128);
        readonly Vector2[] _r = new Vector2[Many];
        readonly List<int> _v = new List<int>(16);
        const int Many = 48;
        Vector2 _rest, _last, _last2, _lastDir;
        double _lastT = -9, _lastT2, _restT, _quietSince = -1, _endT;
        float _peak, _speed, _quiet;
        bool _has, _two, _tail, _waiting;
        int _pieceFrom;
        Vector2 _cameBy;            // the way the hand came to where the piece begins

        public static int Bit(Sign s) => 1 << (int)s;
        bool Is(Sign s) => (Wanted & Bit(s)) != 0;

        public void Reset()
        {
            _p.Clear();
            _t.Clear();
            _has = _two = _tail = _waiting = Drawing = false;
            _lastT = -9;
            _peak = _speed = 0f;
            _quietSince = -1;
            _pieceFrom = 0;
        }

        /// <summary>A camera sample of the hand. True when it finished a sign.</summary>
        public bool Sample(double t, Vector2 p, out SignRead read)
        {
            read = default;
            if (t - _lastT > 0.30 || !_has)
            {
                Reset();
                _has = true;
                _rest = _last = p;
                _restT = _lastT = t;
                return false;
            }
            float dt = (float)(t - _lastT);
            if (dt < 0.008f) return false;
            var step = p - _last;
            float speed = step.magnitude / dt;
            // (over two samples as well: the camera's noise alone moves a resting hand quicker than a hand rests)
            if (_two && t - _lastT2 < 0.2) speed = Mathf.Min(speed, (p - _last2).magnitude / (float)(t - _lastT2));
            _speed = speed;
            var before = _last;
            _last2 = _last;
            _lastT2 = _lastT;
            _two = true;
            _last = p;
            _lastT = t;
            if (_tail)
            {
                // the rest of a move that has counted: let go until the hand rests or turns
                bool turned = Vector2.Dot(step, _lastDir) < -0.2f * step.magnitude && step.magnitude > 0.03f;
                if (speed < Rest || speed < Slow * _peak || turned)
                {
                    _tail = false;
                    _rest = turned ? before : p;
                    _restT = turned ? t - dt : t;
                    _peak = 0f;
                }
                else
                {
                    _lastDir = Vector2.Lerp(_lastDir, step.normalized, 0.5f).normalized;
                    return false;
                }
            }
            if (!Drawing)
            {
                if (speed < Rest)
                {
                    _rest = Vector2.Lerp(_rest, p, 0.5f);
                    _restT = t;
                }
                if (_waiting && t - _endT > Join)
                {
                    // nothing followed: whatever it may be by itself
                    if (Both(How.Over, t, out read)) return true;
                    _waiting = false;
                    _p.Clear();
                    _t.Clear();
                }
                if (Vector2.Distance(p, _rest) < Leave) return false;
                Drawing = true;
                if (!_waiting)
                {
                    _p.Clear();
                    _t.Clear();
                    _p.Add(_rest);
                    _t.Add(_restT);
                }
                _pieceFrom = Mathf.Max(0, _p.Count - 1);
                _waiting = false;
                _peak = 0f;
                _quietSince = -1;
            }
            _p.Add(p);
            _t.Add(t);
            _peak = Mathf.Max(_peak, Mathf.Min(speed, 9f));
            bool quiet = speed < Mathf.Max(Rest, Slow * _peak);
            if (!quiet) _quietSince = -1;
            else if (_quietSince < 0) _quietSince = t - dt;
            _quiet = quiet ? (float)(t - _quietSince) : 0f;
            bool ended = _quiet > 0.045f;
            // ---- as early as it's sure
            if (Both(ended ? How.Paused : How.Going, t, out read)) return true;
            if (_quiet > 0.13f)
            {
                Drawing = false;
                _waiting = true;
                _endT = t;
                _rest = p;
                _restT = t;
            }
            if (_p.Count > 110 || _p.Count > 0 && t - _t[0] > 3.6) Forget(p, t);
            return false;
        }

        /// <summary>The hand is gone: what it drew so far is read once.</summary>
        public bool Lost(double t, out SignRead read)
        {
            read = default;
            bool yes = (Drawing || _waiting) && Both(How.Over, t, out read);
            Reset();
            return yes;
        }

        void Forget(Vector2 p, double t)
        {
            // too long for any sign: only its newest second stays
            int from = _p.Count - 1;
            while (from > 0 && t - _t[from] < 1.0) from--;
            _p.RemoveRange(0, from);
            _t.RemoveRange(0, from);
            _pieceFrom = Mathf.Max(0, _pieceFrom - from);
        }

        /// <summary>How far a stroke has come: the hand still goes on, it paused (a second half may follow), it's over.</summary>
        enum How { Going, Paused, Over }

        /// <summary>The whole (with what waited before it), then this piece alone.</summary>
        bool Both(How how, double t, out SignRead read) =>
            Try(0, how, t, out read) || _pieceFrom > 0 && Try(_pieceFrom, how, t, out read);

        bool Try(int from, How how, double t, out SignRead read)
        {
            read = default;
            if (_p.Count - from < 3) return false;
            if (!Find(from, how, out var sign, out int a, out int b)) return false;
            var pts = new Vector2[b - a + 1];
            for (int i = a; i <= b; i++) pts[i - a] = _w[i];
            read = new SignRead { Sign = sign, Wanted = true, Points = pts, Time = t };
            // the rest of this move belongs to it
            var d = _p.Count > 1 ? _p[_p.Count - 1] - _p[_p.Count - 2] : Vector2.zero;
            _lastDir = d.sqrMagnitude > 1e-8f ? d.normalized : Vector2.right;
            var end = _p[_p.Count - 1];
            _p.Clear();
            _t.Clear();
            Drawing = _waiting = false;
            _pieceFrom = 0;
            _tail = how == How.Going;
            _rest = end;
            _restT = t;
            return true;
        }

        // ------------------------------------------------------------------------------------------------ what is it?

        /// <summary>Reads a finished stroke by itself (a test, a bench).</summary>
        public static bool Read(IReadOnlyList<Vector2> stroke, int wanted, out Sign sign)
        {
            var r = new SignReader { Wanted = wanted };
            foreach (var q in stroke) { r._p.Add(q); r._t.Add(0); }
            return r.Find(0, How.Over, out sign, out _, out _);
        }

        bool Find(int from, How how, out Sign sign, out int a, out int b)
        {
            sign = default;
            a = 0;
            b = 0;
            Clean(from);
            _cameBy = from > 0 ? _p[from] - _p[Mathf.Max(0, from - 5)] : Vector2.zero;
            int n = _w.Count;
            if (n < 3) return false;
            b = n - 1;
            Vector2 lo = _w[0], hi = _w[0];
            float path = 0f;
            for (int i = 0; i < n; i++)
            {
                lo = Vector2.Min(lo, _w[i]);
                hi = Vector2.Max(hi, _w[i]);
                if (i > 0) path += Vector2.Distance(_w[i], _w[i - 1]);
            }
            float size = Mathf.Max(hi.x - lo.x, hi.y - lo.y);
            if (size < ShapeLeast) return false;
            if (Is(Sign.Ring) && Ring(0, n - 1, how != How.Going, out a)) { sign = Sign.Ring; return true; }
            // ---- its corners
            Corners(0, n - 1, 0.13f * size);
            // a run-up or a tail much shorter than the rest is none of it
            float longest = 0f;
            for (int i = 1; i < _v.Count; i++) longest = Mathf.Max(longest, Leg(i));
            while (_v.Count > 2 && Leg(_v.Count - 1) < 0.24f * longest) _v.RemoveAt(_v.Count - 1);
            while (_v.Count > 2 && Leg(1) < 0.24f * longest) _v.RemoveAt(0);
            int m = _v.Count;
            // the longest reading that is worn, from the newest end back
            for (int legs = Mathf.Min(m - 1, 6); legs >= 1; legs--)
                for (int s = m - 1 - legs; s >= 0; s--)
                {
                    int e = s + legs;
                    if (e != m - 1 && legs > 1) continue;                       // a sign with corners ends where the hand is
                    if (!Shape(s, e, e == m - 1 ? how : How.Over, out sign)) continue;
                    if (!Is(sign)) continue;
                    a = _v[s];
                    b = _v[e];
                    return true;
                }
            return false;
        }

        float Leg(int i) => Vector2.Distance(_w[_v[i]], _w[_v[i - 1]]);

        /// <summary>Corners <paramref name="s"/> .. <paramref name="e"/> as one sign.</summary>
        bool Shape(int s, int e, How how, out Sign sign)
        {
            sign = default;
            bool moving = how == How.Going;
            int legs = e - s;
            Vector2 a = _w[_v[s]], b = _w[_v[e]];
            if (legs == 1) return Line(a, b, s, e, how, out sign);
            if (legs == 3 && Is(Sign.Bolt) && Bolt(s, moving)) { sign = Sign.Bolt; return true; }
            // ---- V and Λ: down and up again, or up and down, while going one way across
            if (legs > 4) return false;
            int k = _v[s], kk = _v[s];
            for (int i = _v[s]; i <= _v[e]; i++)
            {
                if (_w[i].y < _w[k].y) k = i;
                if (_w[i].y > _w[kk].y) kk = i;
            }
            bool vee = VeeAt(a, _w[k], b, 1f, moving), roof = VeeAt(a, _w[kk], b, -1f, moving);
            if (!vee && !roof) return false;
            if (vee && roof) vee = Mathf.Min(a.y, b.y) - _w[k].y > _w[kk].y - Mathf.Max(a.y, b.y);
            sign = vee ? Sign.Vee : Sign.Roof;
            if (!Is(sign)) return false;
            // between two bars drawn down and up and a narrow V: a bar worn as well wants a wider V
            float across = Mathf.Abs(a.x - b.x), high = Mathf.Abs(((a + b) * 0.5f - _w[vee ? k : kk]).y);
            if (Is(Sign.Bar) && across < 0.42f * high) return false;
            // half a ring is no V yet
            int c = vee ? k : kk;
            if (moving && Is(Sign.Ring) && Bow(_v[s], c) + Bow(c, _v[e]) > 0.12f * high) return false;
            // up and down or down and up only once
            return Turns(_v[s], _v[e]) < 5.4f;
        }

        bool VeeAt(Vector2 a, Vector2 c, Vector2 b, float up, bool moving)
        {
            float ya = (a.y - c.y) * up, yb = (b.y - c.y) * up;
            float high = Mathf.Max(ya, yb), low = Mathf.Min(ya, yb), across = Mathf.Abs(a.x - b.x);
            if (high < ShapeLeast) return false;
            if (low < (moving ? 0.72f : 0.36f) * high) return false;
            if (across < 0.26f * high || across > 3.6f * high) return false;
            float side = Mathf.Sign(b.x - a.x);
            return (c.x - a.x) * side > -0.18f * across && (b.x - c.x) * side > -0.18f * across;
        }

        bool Line(Vector2 a, Vector2 b, int s, int e, How how, out Sign sign)
        {
            sign = default;
            var d = b - a;
            float far = d.magnitude;
            if (far < LineLeast) return false;
            float lean = Mathf.Atan2(Mathf.Abs(d.y), Mathf.Abs(d.x)) * Mathf.Rad2Deg;     // 0 across, 90 up and down
            bool cornered = Is(Sign.Vee) || Is(Sign.Roof) || Is(Sign.Bolt);
            sign = lean < 45f ? Sign.Dash : Sign.Bar;
            float off = sign == Sign.Dash ? lean : 90f - lean;
            bool other = sign == Sign.Dash ? Is(Sign.Bar) || cornered : Is(Sign.Dash) || cornered;
            if (off > (other ? Lean : LeanAlone)) return false;
            // a piece of something with corners or of a ring? It goes on from a leg before, or into one after
            var into = s > 0 ? Mathf.Abs(Turn(a - _w[_v[s - 1]], d)) : _cameBy.sqrMagnitude > 0.01f ? Mathf.Abs(Turn(_cameBy, d)) : 180f;
            var on = e < _v.Count - 1 ? Mathf.Abs(Turn(d, _w[_v[e + 1]] - b)) : 180f;
            float back = Is(Sign.Bolt) ? 158f : 132f;
            if (on < back) return false;
            if (how != How.Over && Is(Sign.Bolt) && into > 92f && into < 158f) return false;
            if (how == How.Going && Is(Sign.Ring) && into < 105f) return false;
            // a bar that leans may be the first half of a V
            bool corners = sign == Sign.Bar && (Is(Sign.Vee) || Is(Sign.Roof)), half = corners && off > 12f;
            // (a hand only slows down in a V's corner; at a bar's end it stays)
            if (how == How.Paused) return !half && (!corners || _quiet > 0.12f);
            if (how == How.Over)
            {
                // (the hand went on: across the same way, as a V does, or back?)
                if (half && e < _v.Count - 1 && (_w[_v[e + 1]].x - b.x) * d.x > 0f) return false;
                return true;
            }
            // still going: once it slows down, unless it may be a V's first half or the start of a ring
            if (corners || _speed > (Is(Sign.Ring) ? 0.8f : 1f) * SlowEarly * _peak) return false;
            return !Is(Sign.Ring) || Bow(_v[s], _v[e]) < 0.07f * far;
        }

        bool Bolt(int s, bool moving)
        {
            Vector2 a = _w[_v[s]], b = _w[_v[s + 1]], c = _w[_v[s + 2]], d = _w[_v[s + 3]];
            float t1 = Turn(b - a, c - b), t2 = Turn(c - b, d - c);
            if (t1 * t2 >= 0f || Mathf.Abs(t1) < 78f || Mathf.Abs(t2) < 78f || Mathf.Abs(t1 + t2) > 55f) return false;
            float l1 = (b - a).magnitude, l2 = (c - b).magnitude, l3 = (d - c).magnitude, most = Mathf.Max(l1, Mathf.Max(l2, l3));
            return Mathf.Min(l1, l2) > 0.28f * most && l3 > (moving ? 0.75f : 0.30f) * most;
        }

        /// <summary>A ring among points <paramref name="i0"/> .. <paramref name="i1"/>, from its newest end back: how far the hand has turned one way round.</summary>
        bool Ring(int i0, int i1, bool ended, out int from)
        {
            from = i0;
            int n = Resample(i0, i1);
            for (int k = 0; k < 3; k++)
            {
                var q = _r[0];
                for (int i = 1; i + 1 < n; i++) { var c = _r[i]; _r[i] = (q + c * 2f + _r[i + 1]) * 0.25f; q = c; }
            }
            // walk back from the end adding up the turning
            float turn = 0f, path = 0f;
            Vector2 lo = _r[n - 1], hi = lo;
            float area = 0f;
            for (int i = n - 1; i >= 1; i--)
            {
                path += Vector2.Distance(_r[i], _r[i - 1]);
                lo = Vector2.Min(lo, _r[i - 1]);
                hi = Vector2.Max(hi, _r[i - 1]);
                area += Cross(_r[i], _r[i - 1]);
                if (i + 2 < n && i - 2 >= 0) turn += Turn(_r[i] - _r[i - 2], _r[i + 1] - _r[i - 1]);
                var size = hi - lo;
                float big = Mathf.Max(size.x, size.y), small = Mathf.Min(size.x, size.y);
                if (big < ShapeLeast * 1.15f || small < 0.42f * big) continue;
                float open = Vector2.Distance(_r[n - 1], _r[i - 1]);
                float full = Mathf.Abs(area + Cross(_r[i - 1], _r[n - 1])) * 0.5f / (size.x * size.y);
                if (full < (Is(Sign.Vee) || Is(Sign.Roof) || Is(Sign.Bolt) ? 0.55f : 0.48f)) continue;
                float t = Mathf.Abs(turn);
                bool closed = open < 0.34f * big;
                if (t > 300f || t > 235f && closed || ended && t > 215f && open < 0.5f * big)
                {
                    from = i0 + Mathf.RoundToInt((i1 - i0) * (float)(i - 1) / (n - 1));
                    return true;
                }
            }
            return false;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        /// <summary>Degrees from one direction to the next, left positive.</summary>
        static float Turn(Vector2 a, Vector2 b) => a.sqrMagnitude < 1e-9f || b.sqrMagnitude < 1e-9f ? 0f : Mathf.Atan2(Cross(a, b), Vector2.Dot(a, b)) * Mathf.Rad2Deg;

        /// <summary>All the turning of a piece, both ways (radians).</summary>
        float Turns(int i0, int i1)
        {
            int n = Resample(i0, i1);
            float sum = 0f;
            for (int i = 6; i + 6 < n; i += 6) sum += Mathf.Abs(Turn(_r[i] - _r[i - 6], _r[i + 6] - _r[i]));
            return sum * Mathf.Deg2Rad;
        }

        /// <summary>How far a piece bows away from the straight line between its ends.</summary>
        float Bow(int i0, int i1)
        {
            Vector2 a = _w[i0], d = _w[i1] - a;
            float l = d.magnitude, most = 0f;
            if (l < 1e-5f) return 0f;
            for (int i = i0 + 1; i < i1; i++) most = Mathf.Max(most, Mathf.Abs(Cross(d, _w[i] - a)) / l);
            return most;
        }

        // ------------------------------------------------------------------------------------------------ the points

        /// <summary>The stroke without the pose model's jumps: a point far off the line between its neighbours, which are close to each other, goes there.</summary>
        void Clean(int from)
        {
            _w.Clear();
            for (int i = from; i < _p.Count; i++)
            {
                var q = _p[i];
                if (i > from && i + 1 < _p.Count)
                {
                    Vector2 mid = (_p[i - 1] + _p[i + 1]) * 0.5f;
                    if (Vector2.Distance(q, mid) > 0.26f + 0.5f * Vector2.Distance(_p[i - 1], _p[i + 1])) q = mid;
                }
                // (a slow hand's samples lie closer than the camera's noise: only every few hundredths, the newest always)
                if (_w.Count == 0 || Vector2.Distance(q, _w[_w.Count - 1]) > 0.045f) _w.Add(q);
                else if (i == _p.Count - 1 && _w.Count > 1) _w[_w.Count - 1] = q;
            }
        }

        int Resample(int i0, int i1)
        {
            float path = 0f;
            for (int i = i0 + 1; i <= i1; i++) path += Vector2.Distance(_w[i], _w[i - 1]);
            float step = path / (Many - 1), have = 0f;
            _r[0] = _w[i0];
            int n = 1;
            for (int i = i0 + 1; i <= i1 && n < Many; i++)
            {
                float l = Vector2.Distance(_w[i], _w[i - 1]);
                while (have + l >= step * n - 1e-6f && n < Many && l > 0f)
                {
                    _r[n] = Vector2.Lerp(_w[i - 1], _w[i], (step * n - have) / l);
                    n++;
                }
                have += l;
            }
            while (n < Many) _r[n++] = _w[i1];
            return n;
        }

        /// <summary>The corners of points i0 .. i1 (Douglas and Peucker): <see cref="_v"/> holds their places.</summary>
        void Corners(int i0, int i1, float off)
        {
            _v.Clear();
            _v.Add(i0);
            Split(i0, i1, off, 0);
            _v.Add(i1);
        }

        void Split(int i0, int i1, float off, int deep)
        {
            if (i1 - i0 < 2 || deep > 7) return;
            Vector2 a = _w[i0], d = _w[i1] - a;
            float l = d.magnitude, most = 0f;
            int at = -1;
            for (int i = i0 + 1; i < i1; i++)
            {
                // (from the piece itself, not the endless line: a hand that went out and came back has a corner)
                var q = _w[i] - a;
                float u = l > 1e-5f ? Mathf.Clamp01(Vector2.Dot(q, d) / (l * l)) : 0f;
                float far = (q - d * u).magnitude;
                if (far > most) { most = far; at = i; }
            }
            if (at < 0 || most < off) return;
            Split(i0, at, off, deep + 1);
            _v.Add(at);
            Split(at, i1, off, deep + 1);
        }
    }
}
