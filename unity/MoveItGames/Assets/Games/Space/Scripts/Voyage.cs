using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Space
{
    public enum Place { Planet, Space, Launch, Warp }

    /// <summary>What just happened out there: the game answers with sound, light, colour. (Away: its number is the system he goes to.)</summary>
    public enum Happens { Caught, Left, Found, Shows, Launched, Arrived, AllHere, Away, Here, Whole, Bit }

    /// <summary>A planet as he meets it: its ground, him on it, how much of it he has seen, where a launch star stands.</summary>
    public sealed class Stop
    {
        public Planet Planet;
        public Ground Ground;
        public Astronaut Him;
        public bool Found;
        /// <summary>Where he first touched it: its colours come from there; how far they have come (m; under 0: it sleeps).</summary>
        public Vector3 WokeAt = Vector3.up;
        public float Seen = -1f;
        /// <summary>How far the colours are to come: over the horizon he has seen so far.</summary>
        public float Horizon;
        /// <summary>Half way round it (m): the colours are everywhere.</summary>
        public float Round => Mathf.PI * Radius;
        public bool Whole => Seen >= Round;
        /// <summary>A launch star: where it stands, how high its middle is, for how long the colours have been there (s; under 0: he hasn't come upon it).</summary>
        public bool HasStar;
        public Vector3 StarUp;
        public float StarHigh, StarFor = -1f;
        /// <summary>Where it flings him: a planet of this system, or else another system (-1: not that).</summary>
        public int Leads = -1, Out = -1;
        public Vector3 At => Planet.At;
        public float Radius => Planet.Radius;
        public Vector3 StarAt => At + StarUp * (Radius + StarHigh);
    }

    /// <summary>
    /// The astronaut in one star system (2026-12-24, the user: "explore the space to find planets until you find them all ... the feel like mario galaxy"; opened up on 2026-12-25: "it feels kind of linear and not
    /// exploring"). Nothing here leads him: the planets lie all round their star, the other stars stand in the sky and he can fly to any of them, whenever he likes. On and round a planet he is that planet's
    /// <see cref="Astronaut"/>: he runs, leaps, swims, flies, and down is its middle. It sleeps till he lands, and its colours come only as far as he has seen it: what is behind the horizon he finds by going there.
    /// High enough he is out in space, where the open arms carry him the way he looks, the quicker the emptier it is, and the hanging ones let the nearest planet draw him in, so that he is never lost. Here and
    /// there a launch star stands on a planet: a shortcut to somewhere far, for whoever comes upon it.
    /// </summary>
    public sealed class Voyage
    {
        /// <summary>His pace in space, how much more of it where nothing is near; what a leap with the arms open adds; the fastest a planet draws him (m a second).</summary>
        public const float Cruise = 34f, Emptier = 1.5f, Boost = 30f, DrawnMost = 30f;
        /// <summary>From one star to another (m a second).</summary>
        public const float Fastest = 900f;
        /// <summary>How near the launch star takes him, a mote of star dust comes to him (m).</summary>
        public const float StarTakes = 2.6f, BitTakes = 2.4f;
        /// <summary>How fast a planet's colours run (m a second).</summary>
        public const float Runs = 26f;
        /// <summary>How far off the way he looks a planet or a star may be for the level arms to bend to it (radians).</summary>
        public const float Bends = 0.45f;

        public readonly StarSystem System;
        public readonly List<Stop> Stops = new List<Stop>();
        /// <summary>The other stars one can fly to: which, where in this sky, whether everything there is found.</summary>
        public readonly List<(int system, Vector3 way, bool whole)> Doors = new List<(int, Vector3, bool)>();
        public readonly List<(Happens what, int stop, float much)> Events = new List<(Happens, int, float)>();

        public Place Place { get; private set; }
        /// <summary>The planet he is on or round, or the one he was at last.</summary>
        public int Here { get; private set; }
        public Stop Stop => Stops[Here];
        public Astronaut Him => Stop.Him;
        public Vector3 At { get; private set; }
        /// <summary>The way he looks and goes, where his head points.</summary>
        public Vector3 Ahead { get; private set; }
        public Vector3 Up { get; private set; }
        public Vector3 Way { get; private set; }
        public float Speed => Way.magnitude;
        /// <summary>In space: how much he turns (-1..1), how the arms are.</summary>
        public float Lean { get; private set; }
        public bool Wings { get; private set; }
        /// <summary>The launch: where it goes (-1: out of this system), how far along it is (0..1).</summary>
        public int To { get; private set; } = -1;
        public float Along { get; private set; }
        /// <summary>The system he is on his way to (-1: none), the way there; he has left this one for good: the next one comes as soon as it is ready.</summary>
        public int Toward { get; private set; } = -1;
        public Vector3 Heading { get; private set; }
        public bool Gone { get; private set; }

        float _push, _low, _level, _rests, _steered, _aimed, _seconds, _from;
        int _aim = -1;
        bool _settled, _in, _back;
        Vector3 _keel = Vector3.up, _a, _b, _c, _d, _upFrom, _upTo;

        /// <summary>Motes of star dust: where, whether still there.</summary>
        public readonly List<(Vector3 at, bool there)> Bits = new List<(Vector3, bool)>();

        public Voyage(StarSystem system, System.Func<Planet, Ground> ground, System.Func<int, bool> found, Galaxy galaxy = null, System.Func<int, bool> whole = null)
        {
            System = system;
            foreach (var p in system.Planets)
            {
                var g = ground(p);
                var s = new Stop { Planet = p, Ground = g, Him = new Astronaut(g), Found = found(p.Id) };
                if (s.Found) s.Seen = s.Horizon = s.Round;
                s.Him.Jet.Top = p.Reach + 14f;
                Stops.Add(s);
            }
            if (galaxy == null) return;
            foreach (int o in system.Links) Doors.Add((o, galaxy.Toward(system.Id, o), whole != null && whole(o)));
            // the shortcuts: to the lone planet and back again; in one system of four another one, far away across the galaxy
            int lone = system.Lone, near = 1 + system.Id % (Stops.Count - 2);
            Stops[near].Leads = lone;
            Stops[lone].Leads = near;
            if (system.Id % 4 != 1 || Stops.Count < 5) return;
            int from = 1 + (near % (Stops.Count - 2)), to = (system.Id * 37 + 11) % galaxy.All.Count;
            while (to == system.Id || system.Links.Contains(to)) to = (to + 1) % galaxy.All.Count;
            Stops[from].Out = to;
        }

        public int Left { get { int n = 0; foreach (var s in Stops) if (!s.Found) n++; return n; } }

        /// <summary>The launch stars take their places (once it is known what stands on the planets).</summary>
        void Settle()
        {
            if (_settled) return;
            _settled = true;
            for (int i = 0; i < Stops.Count; i++) if (Stops[i].Leads >= 0 || Stops[i].Out >= 0) Star(i);
        }

        /// <summary>He stands on a planet of this system (the journey's start).</summary>
        public void Stand(int stop, Vector3 up, Vector3 ahead)
        {
            Settle();
            Here = stop;
            Place = Place.Planet;
            Him.Stand(up, ahead);
            Follow();
            if (!Stop.Found) Find(up);
        }

        /// <summary>He comes flying in from another star, that way.</summary>
        public void Arrive(Vector3 way, Vector3 up)
        {
            Settle();
            Heading = way.normalized;
            Here = System.Lone;
            Place = Place.Warp;
            _in = true;
            Along = 0f;
            // (past the lone planet, not into it)
            var side = Stops[System.Lone].At - Heading * Vector3.Dot(Stops[System.Lone].At, Heading);
            _a = side.magnitude < 170f ? -side.normalized * (170f - side.magnitude) : Vector3.zero;
            _from = System.Rim + 1100f;
            At = _a - Heading * _from;
            Way = Heading * Fastest;
            Ahead = Heading;
            Up = (up - Heading * Vector3.Dot(up, Heading)).normalized;
            if (Up.sqrMagnitude < 0.5f) Up = Globe.Side(Heading);
        }

        // ---- a step

        public void Step(float dt, Moves m)
        {
            Events.Clear();
            Wings = m.Wings;
            if (Place == Place.Planet) Round(dt, m);
            else if (Place == Place.Space) Fly(dt, m);
            else if (Place == Place.Launch) Fling(dt);
            else Rush(dt, m);
            See(dt);
            for (int i = 0; i < Bits.Count; i++)
                if (Bits[i].there && (Bits[i].at - At).sqrMagnitude < BitTakes * BitTakes) { Bits[i] = (Bits[i].at, false); Events.Add((Happens.Bit, i, 1f)); }
        }

        /// <summary>The colours run as far as he has seen; behind him, when he has gone on, all the way round.</summary>
        void See(float dt)
        {
            for (int i = 0; i < Stops.Count; i++)
            {
                var s = Stops[i];
                if (!s.Found) continue;
                if (Place == Place.Planet && i == Here)
                {
                    float r = s.Radius, over = Mathf.Max(0f, s.Him.Altitude) + 3f;
                    // (a little short of the horizon: he sees where it is still dark, and that it lights up before him)
                    s.Horizon = Mathf.Max(s.Horizon, (Globe.Between(s.WokeAt, Up) + 0.8f * Mathf.Acos(r / (r + over))) * r);
                    // (nearly all of it seen: the rest comes by itself)
                    if (s.Horizon > 0.8f * s.Round) s.Horizon = s.Round + 1f;
                }
                else s.Horizon = s.Round + 1f;
                bool whole = s.Whole;
                s.Seen = Mathf.MoveTowards(s.Seen, s.Horizon, Runs * dt);
                if (!whole && s.Whole && Place == Place.Planet && i == Here) Events.Add((Happens.Whole, i, 1f));
                if (!s.HasStar) continue;
                if (s.StarFor >= 0f) s.StarFor += dt;
                else if (s.Seen > Globe.Between(s.WokeAt, s.StarUp) * s.Radius + 2f) { s.StarFor = 0f; Events.Add((Happens.Shows, i, 1f)); }
            }
        }

        void Follow()
        {
            var h = Him;
            Up = h.Up;
            Ahead = h.Ahead;
            At = Stop.At + h.Up * (Stop.Radius + h.Altitude);
            float slope = h.Going == Going.Jet ? h.Jet.Slope : 0f;
            Way = h.Going == Going.Jet ? h.Jet.Way * h.Jet.Speed : h.Ahead * h.Pace + h.Up * h.Rise;
            Lean = h.Going == Going.Jet ? h.Jet.Bank : 0f;
        }

        void Round(float dt, Moves m)
        {
            var s = Stop;
            // the arms simply held out: down to a planet he doesn't know yet; from one he knows, after a while, up and away
            bool level = m.Wings && Mathf.Abs(m.Climb) < 0.25f;
            _level = level && s.Found ? _level + dt : 0f;
            if (level) m.Climb = !s.Found ? -0.35f : Mathf.Max(m.Climb, 0.7f * Mathf.Clamp01((_level - 3.5f) / 1.5f));
            s.Him.Step(dt, m);
            Follow();
            // found: he stands on it, or flies low over it
            _low = s.Him.Going == Going.Jet && s.Him.Clearance < 6.5f ? _low + dt : 0f;
            if (!s.Found && (s.Him.Going == Going.Foot || _low > 0.35f)) Find(Up);
            _rests = Mathf.Max(0f, _rests - dt);
            if (s.HasStar && s.StarFor > 0.5f && _rests <= 0f && (s.StarAt - (At + Up * 0.9f)).sqrMagnitude < StarTakes * StarTakes) { Launch(s.Leads, s.Out); return; }
            float high = s.Him.Altitude;
            // (one he knows lets him go sooner)
            if (s.Him.Going == Going.Jet && high > s.Planet.Reach * (s.Found ? 0.72f : 1f) && s.Him.Jet.Slope > 0f)
            {
                Place = Place.Space;
                _keel = Up;
                _steered = 0f;
                _back = false;
                Events.Add((Happens.Left, Here, 1f));
                return;
            }
            // from one planet's air into another's
            if (s.Him.Going != Going.Foot) Other(high);
        }

        void Other(float mine)
        {
            for (int i = 0; i < Stops.Count; i++)
            {
                if (i == Here) continue;
                float over = (At - Stops[i].At).magnitude - Stops[i].Radius;
                if (over < Stops[i].Planet.Reach && over < mine * 0.8f) { Catch(i); return; }
            }
        }

        void Catch(int i)
        {
            Here = i;
            var s = Stops[i];
            var from = At - s.At;
            float d = from.magnitude;
            s.Him.Enter(from / d, d - s.Radius, Way, Up, Wings);
            Place = Place.Planet;
            _push = 0f;
            _low = _level = 0f;
            Events.Add((Happens.Caught, i, 1f));
            Follow();
        }

        // ---- out in space

        /// <summary>The nearest planet from there (-1: none); <paramref name="unfound"/>: that he hasn't found.</summary>
        public int Nearest(Vector3 from, bool unfound)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < Stops.Count; i++)
            {
                if (unfound && Stops[i].Found) continue;
                float d = (Stops[i].At - from).magnitude - Stops[i].Radius;
                if (d < least) { least = d; best = i; }
            }
            return best;
        }

        public static float Angle(Vector3 a, Vector3 b) => Globe.Between(a.normalized, b.normalized);

        /// <summary>Turns a direction toward another by at most so much.</summary>
        static Vector3 Bent(Vector3 v, Vector3 to, float most)
        {
            float a = Angle(v, to);
            if (a <= most || a < 1e-4f) return to.normalized;
            var axis = Vector3.Cross(v, to);
            if (axis.sqrMagnitude < 1e-8f) axis = Globe.Side(v);
            return Globe.Turned(v, axis.normalized, most).normalized;
        }

        /// <summary>How empty it is round here (0: something is near, 1: nothing is).</summary>
        public float Empty(Vector3 at)
        {
            float least = at.magnitude - System.StarRadius - 20f;
            foreach (var s in Stops) least = Mathf.Min(least, (s.At - at).magnitude - s.Radius - s.Planet.Reach);
            float k = Mathf.Clamp01((least - 15f) / 110f);
            return k * k * (3f - 2f * k);
        }

        void Fly(float dt, Moves m)
        {
            float empty = Empty(At), far = At.magnitude;
            if (m.Wings)
            {
                // out here up is the system's own, he comes round to it slowly: that is the turn one feels on leaving a planet's underside
                _keel = Bent(_keel, Vector3.up, 1.15f * dt);
                float slope = Mathf.Asin(Mathf.Clamp(Vector3.Dot(Ahead, _keel), -1f, 1f));
                var flat = Ahead - _keel * Mathf.Sin(slope);
                flat = flat.sqrMagnitude > 1e-5f ? flat.normalized : Globe.Toward(_keel, Up);
                float roll = Mathf.Clamp(m.Roll, -1f, 1f), climb = Mathf.Clamp(m.Climb, -1f, 1f);
                // hands nearly level: he goes where he looks, and bends to what is there, whether he knows it or not
                int best = -1, door = -1;
                float bend = Bends;
                for (int i = 0; i < Stops.Count; i++)
                {
                    var to = Stops[i].At - At;
                    float off = Angle(Ahead, to) - 0.6f * Mathf.Asin(Mathf.Min(1f, Stops[i].Radius / to.magnitude)) + (Stops[i].Found ? 0.10f : 0f);
                    if (off < bend) { bend = off; best = i; }
                }
                // out past the planets the other stars are places too, for whoever steers there himself, or has found all there is here
                if (Mathf.Abs(roll) > 0.3f || Mathf.Abs(climb) > 0.4f) _steered += dt;
                bool outward = far > System.Rim && Vector3.Dot(Ahead, At) > 0f, own = _steered > 0.25f || Left == 0;
                if (outward && own)
                    for (int i = 0; i < Doors.Count; i++)
                    {
                        float off = Angle(Ahead, Doors[i].way);
                        if (off < bend) { bend = off; door = i; best = -1; }
                    }
                // (he has looked at it for a moment: two may stand close together)
                bool at = door >= 0 && bend < 0.22f;
                _aimed = at && door == _aim ? _aimed + dt : 0f;
                _aim = at ? door : -1;
                if (_aimed > 0.45f && far > System.Rim + 30f) { Leave(Doors[door].system, Doors[door].way); return; }
                float turn = roll * (0.5f + 0.5f * Mathf.Abs(roll)) * 1.25f, wanted = climb * 0.95f, quiet = 1f - Mathf.Clamp01(Mathf.Abs(roll) * 2.2f);
                // past the last planet with nothing before him he comes round: to one he hasn't found, or, when he has them all, to another star
                if (best >= 0 || door >= 0 || far < 0.6f * System.Rim) _back = false;
                else if (own) _back = outward && far > System.Edge && (quiet > 0.5f || far > 1.5f * System.Edge);      // (he may have his way for a while)
                else if (outward) _back = true;
                Vector3? there = null;
                if (_back)
                {
                    int next = Nearest(At, true);
                    if (next >= 0) there = (Stops[next].At - At).normalized;
                    else there = Doors.Count > 0 ? Doors[Door()].way : -At.normalized;
                    quiet = 1f;
                }
                else if (door >= 0) there = Doors[door].way;
                else if (best >= 0) there = Round((Stops[best].At - At).normalized, best);
                if (there.HasValue)
                {
                    var to = there.Value;
                    var on = to - _keel * Vector3.Dot(to, _keel);
                    if (on.sqrMagnitude > 1e-5f)
                    {
                        float side = Mathf.Atan2(Vector3.Dot(Vector3.Cross(_keel, flat), on), Vector3.Dot(flat, on)), most = _back ? 1.5f : 0.6f;
                        turn = turn * (_back ? 0f : 1f) + Mathf.Clamp(side * 1.6f, -most, most) * quiet;
                    }
                    wanted = Mathf.Lerp(wanted, Mathf.Asin(Mathf.Clamp(Vector3.Dot(to, _keel), -1f, 1f)), quiet * (1f - Mathf.Clamp01(Mathf.Abs(climb) * 2.2f)));
                }
                Lean += (roll * 1.05f - Lean) * (1f - Mathf.Exp(-dt / 0.07f));
                flat = Globe.Turned(flat, _keel, turn * dt).normalized;
                slope += (wanted - slope) * (1f - Mathf.Exp(-dt / 0.38f));
                Ahead = (flat * Mathf.Cos(slope) + _keel * Mathf.Sin(slope)).normalized;
                Up = (_keel * Mathf.Cos(slope) - flat * Mathf.Sin(slope)).normalized;
                if (m.Jump) _push = Boost;
                _push = Mathf.Max(0f, _push - 13f * dt);
                float pace = Cruise * (1f + Emptier * empty) * (door >= 0 ? 1.5f : 1f);     // (off to another star)
                Way += (Ahead * (pace + _push) - Way) * (1f - Mathf.Exp(-dt / (pace > Speed ? 0.7f : 0.36f)));
            }
            else
            {
                // the arms hang: the planet nearest to where he was going draws him in, one he doesn't know sooner; his feet come round to it
                int best = 0;
                float least = float.MaxValue;
                for (int i = 0; i < Stops.Count; i++)
                {
                    var to = Stops[i].At - At;
                    float d = to.magnitude, much = (d - Stops[i].Radius) * (1f - 0.45f * Vector3.Dot(to / d, Way.normalized)) * (Stops[i].Found ? 1.8f : 1f);
                    if (much < least) { least = much; best = i; }
                }
                var down = (Stops[best].At - At).normalized;
                Way += (down * (DrawnMost * (1f + 2.4f * empty)) - Way) * (1f - Mathf.Exp(-dt / (Speed > DrawnMost * (1f + 2.4f * empty) ? 0.32f : 0.75f)));
                _keel = Bent(_keel, -down, 1.9f * dt);
                Lean *= Mathf.Exp(-dt / 0.2f);
                _push = 0f;
                var flat = Ahead - _keel * Vector3.Dot(Ahead, _keel);
                Ahead = flat.sqrMagnitude > 1e-5f ? flat.normalized : Globe.Toward(_keel, Up);
                Up = _keel;
            }
            At += Way * dt;
            // round the star, never into it
            float near = System.StarRadius + 14f, from = At.magnitude;
            if (from < near)
            {
                var n = At / Mathf.Max(from, 0.01f);
                At = n * near;
                Way -= n * Mathf.Min(0f, Vector3.Dot(Way, n));
                Ahead = (Ahead - n * Mathf.Min(0f, Vector3.Dot(Ahead, n)) * 0.2f).normalized;
                Up = (Up - Ahead * Vector3.Dot(Up, Ahead)).normalized;
            }
            for (int i = 0; i < Stops.Count; i++)
            {
                // (one he has been to lets him fly by, unless he goes down to it)
                float reach = Stops[i].Planet.Reach * (Stops[i].Found && m.Wings ? 0.55f : 1f) - 1.5f;
                if ((At - Stops[i].At).magnitude - Stops[i].Radius < reach) { Catch(i); return; }
            }
        }

        /// <summary>The star he is turned to most, one with something left to find first.</summary>
        int Door()
        {
            int best = 0;
            float least = float.MaxValue;
            for (int i = 0; i < Doors.Count; i++)
            {
                float off = Angle(Ahead, Doors[i].way) + (Doors[i].whole ? 4f : 0f);
                if (off < least) { least = off; best = i; }
            }
            return best;
        }

        /// <summary>The way there past the planets he has been to, and past the star, not through them.</summary>
        Vector3 Round(Vector3 to, int there)
        {
            for (int i = -1; i < Stops.Count; i++)
            {
                if (i == there || i >= 0 && !Stops[i].Found) continue;
                var off = i < 0 ? At : At - Stops[i].At;
                float d = off.magnitude, keep = i < 0 ? System.StarRadius + 26f : Stops[i].Radius + Stops[i].Planet.Reach + 4f;
                off /= Mathf.Max(d, 0.01f);
                if (Vector3.Dot(to, off) > 0.1f) continue;
                to = (to + off * (1.5f * Mathf.Clamp01((keep * 1.7f - d) / (keep * 0.7f)))).normalized;
            }
            return to;
        }

        // ---- found

        void Find(Vector3 up)
        {
            var s = Stop;
            s.Found = true;
            s.WokeAt = up;
            s.Seen = 0f;
            s.Horizon = 0f;
            Events.Add((Happens.Found, Here, 1f));
            if (Left == 0) Events.Add((Happens.AllHere, Here, 1f));
        }

        /// <summary>Where a launch star stands: always the same place, on even dry ground in the open.</summary>
        void Star(int stop)
        {
            var s = Stops[stop];
            var rng = new System.Random(s.Planet.Id * 53 + 5);
            float R() => (float)rng.NextDouble();
            float best = float.MaxValue;
            for (int q = 0; q < 90; q++)
            {
                float y = R() * 1.8f - 0.9f, a = R() * 6.2832f, w = Mathf.Sqrt(1f - y * y);
                var up = new Vector3(w * Mathf.Cos(a), y, w * Mathf.Sin(a));
                float cost = s.Ground.Rough(up, 3f) + (s.Ground.Water(up) ? 6f : 0f) + 0.02f * q;
                foreach (var o in s.Him.Solids) if (Globe.Between(o.up, up) * s.Radius < o.wide + 2.6f) cost += 8f;
                if (cost >= best) continue;
                best = cost;
                s.StarUp = up;
            }
            s.StarHigh = Mathf.Max(0f, s.Ground.Height(s.StarUp)) + 1.9f;
            s.HasStar = true;
            if (s.Found) s.StarFor = 100f;
        }

        // ---- flung

        /// <summary>How near a launch's arc comes to anything on its way (m).</summary>
        float Clear(int to)
        {
            float least = float.MaxValue;
            for (int k = 3; k <= 22; k++)
            {
                var at = Curve(k / 24f);
                least = Mathf.Min(least, at.magnitude - System.StarRadius);
                for (int i = 0; i < Stops.Count; i++) if (i != to && (i != Here || k > 8)) least = Mathf.Min(least, (at - Stops[i].At).magnitude - Stops[i].Radius);
            }
            return least;
        }

        void Launch(int to, int system)
        {
            Place = Place.Launch;
            To = to;
            Along = 0f;
            _a = At;
            _upFrom = Up.sqrMagnitude > 0.5f ? Up : Vector3.up;
            if (to < 0)
            {
                // over the system and out, across the galaxy
                Toward = system;
                Heading = (_upFrom + Vector3.up * 0.4f).normalized;
                _d = At + Heading * 900f;
                _b = At + _upFrom * 120f;
                _c = _d - (_d - At) * 0.35f;
                _upTo = Globe.Side(Heading);
                _seconds = 3.0f;
                Events.Add((Happens.Launched, Here, 1f));
                Events.Add((Happens.Away, system, 1f));
                return;
            }
            var s = Stops[to];
            var back = (At - s.At).normalized;
            // (not straight down onto it: a little aside, so that one sees it come)
            var land = Globe.Along(back, Globe.Toward(back, _upFrom), 0.55f);
            // (nor beside the star that would fling him back: he is here now)
            for (int q = 1; q < 12 && s.HasStar && Globe.Between(land, s.StarUp) < 1.1f; q++) land = Globe.Along(back, Globe.Turned(Globe.Toward(back, _upFrom), back, q * 0.55f), 0.55f + 0.06f * q);
            _d = s.At + land * (s.Radius + 11f);
            float far = (_d - At).magnitude;
            _c = _d + land * Mathf.Clamp(far * 0.35f, 18f, 60f);
            // up first, then over; round whatever is in the way
            var side = Vector3.Cross(_upFrom, (_d - At) / far);
            side = side.sqrMagnitude > 1e-3f ? side.normalized : Globe.Side(_upFrom);
            float best = float.MinValue;
            Vector3 b = default;
            for (int q = 0; q < 9; q++)
            {
                float aside = (q + 1) / 2 * (q % 2 == 0 ? 1f : -1f) * 0.22f * far;
                _b = At + _upFrom * Mathf.Clamp(far * 0.45f, 26f, 190f) + side * aside;
                float clear = Mathf.Min(Clear(to), 30f) - q * 0.5f;
                if (clear > best) { best = clear; b = _b; }
            }
            _b = b;
            _upTo = land;
            _seconds = Mathf.Clamp(1.2f + far / 80f, 2.1f, 5.6f);
            Events.Add((Happens.Launched, Here, 1f));
            // dust along the arc
            for (int i = 1; i <= 12; i++) Bits.Add((Curve(0.10f + 0.07f * i), true));
        }

        /// <summary>Where the launch goes through at <paramref name="t"/> (0..1).</summary>
        public Vector3 Curve(float t)
        {
            float u = 1f - t;
            return _a * (u * u * u) + _b * (3f * u * u * t) + _c * (3f * u * t * t) + _d * (t * t * t);
        }

        void Fling(float dt)
        {
            float was = Along;
            Along = Mathf.Min(1f, Along + dt / _seconds);
            // off like a shot, softly in at the end
            float Eased(float t) => To < 0 ? t * t * (0.4f + 0.6f * t) : t * (1.45f - 0.45f * t * t);
            var at = Curve(Eased(Along));
            Way = dt > 0f ? (at - At) / dt : Way;
            if (was <= 0f) Way = (Curve(0.02f) - _a) / (0.02f * _seconds);
            At = at;
            float k = Along * Along * (3f - 2f * Along);
            var up = _upFrom * (1f - k) + _upTo * k;
            up = up.sqrMagnitude > 0.02f ? up.normalized : Globe.Side(_upTo);
            var way = Way.sqrMagnitude > 1e-4f ? Way.normalized : Ahead;
            // (he lies along his way; his head side stays the arc's outer one)
            var flat = up - way * Vector3.Dot(up, way);
            Ahead = way;
            Up = flat.sqrMagnitude > 1e-3f ? Bent(Up, flat.normalized, 5f * dt) : Up;
            Up = (Up - Ahead * Vector3.Dot(Up, Ahead)).normalized;
            _keel = up;
            Lean *= Mathf.Exp(-dt / 0.2f);
            if (Along < 1f) return;
            if (To < 0) { Place = Place.Warp; _in = false; Along = 1f; Gone = true; Heading = Ahead; return; }
            Here = To;
            var s = Stops[To];
            var from = At - s.At;
            float d = from.magnitude;
            // the last of it is a fall onto his feet
            var land = from / d;
            var on = Way - land * Vector3.Dot(Way, land);
            s.Him.Enter(land, d - s.Radius, on.normalized * 5f - land * 7f, Up, false);
            Place = Place.Planet;
            _low = _level = 0f;
            _rests = 6f;
            Events.Add((Happens.Arrived, Here, 1f));
            Follow();
        }

        // ---- from star to star

        void Leave(int system, Vector3 way)
        {
            Place = Place.Warp;
            Toward = system;
            Heading = way;
            Along = 0f;
            _in = false;
            _from = Speed;
            Events.Add((Happens.Away, system, 1f));
        }

        void Rush(float dt, Moves m)
        {
            Lean += ((_in && Along > 0.6f ? Mathf.Clamp(m.Roll, -1f, 1f) : 0f) - Lean) * (1f - Mathf.Exp(-dt / 0.12f));
            if (!_in)
            {
                // off: he turns to the star, and it goes ever faster
                Along = Mathf.Min(1f, Along + dt / 1.9f);
                Ahead = Bent(Ahead, Heading, 1.6f * dt);
                Up = (Up - Ahead * Vector3.Dot(Up, Ahead)).normalized;
                Way = Ahead * Mathf.Lerp(Mathf.Min(_from, Fastest), Fastest, Along * Along);
                At += Way * dt;
                Gone |= Along >= 1f;
                return;
            }
            // in: the star before him grows, he slows down as he comes among its planets
            const float seconds = 2.6f;
            Along = Mathf.Min(1f, Along + dt / seconds);
            float all = _from - System.Rim - 40f, last = Cruise * (1f + Emptier) * seconds / all;
            float Eased(float t) => last * t + (1f - last) * (1f - Mathf.Pow(1f - t, 2.4f));
            var at = _a + Heading * (all * Eased(Along) - _from);
            Way = dt > 0f ? (at - At) / dt : Way;
            At = at;
            if (Along < 1f) return;
            Way = Heading * (Cruise * (1f + Emptier));
            Place = Place.Space;
            _keel = Up;
            Events.Add((Happens.Here, System.Id, 1f));
        }
    }
}
