using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Space
{
    /// <summary>What the player's body asks for (<see cref="BodyReader"/>, or the keys).</summary>
    public struct Moves
    {
        /// <summary>The arms are out: the jetpack is on.</summary>
        public bool Wings;
        /// <summary>The arms as wings (-1..1): over to the right, up.</summary>
        public float Roll, Climb;
        /// <summary>On foot: how fast (0..1), which way he turns (-1..1, + right).</summary>
        public float Run, Turn;
        /// <summary>This frame: a jump.</summary>
        public bool Jump;
    }

    public enum Going { Foot, Air, Jet }
    public enum Deed { Jumped, TookOff, Landed, Splashed, Boosted }

    /// <summary>
    /// The astronaut on a small round world. On foot he runs, turns and jumps, high and slow as things do on small worlds; with the arms out the jetpack carries
    /// him as <see cref="Flyer"/> flies; with the arms down again he falls a while, his jets catch him, and he lands on his feet. Nothing can hurt him.
    /// </summary>
    public sealed class Astronaut
    {
        /// <summary>How fast he runs, swims (m a second); how fast he turns on foot (radians a second).</summary>
        public const float RunPace = 9f, SwimPace = 4.6f, TurnRate = 2.1f;
        /// <summary>A jump (m a second), what pulls him back, the fastest he falls, the hardest he touches down.</summary>
        public const float JumpSpeed = 9f, Pull = 10f, FallMost = 12f, TouchMost = 4.5f;
        /// <summary>His jets catch a fall from here on (m over the ground).</summary>
        public const float CatchFrom = 9f;
        /// <summary>How deep he lies in the water (m).</summary>
        public const float Deep = 0.75f;

        public readonly Ground Ground;
        public readonly Flyer Jet = new Flyer { Nimble = true };
        /// <summary>What he can't walk through: where it stands, how wide it is (m), how high its top is (m over the water).</summary>
        public readonly List<(Vector3 up, float wide, float top)> Solids = new List<(Vector3, float, float)>();
        public readonly List<(Deed what, float much)> Deeds = new List<(Deed, float)>();

        public Going Going { get; private set; } = Going.Foot;
        public Vector3 Up { get; private set; }
        public Vector3 Ahead { get; private set; }
        public float Altitude { get; private set; }
        /// <summary>Along the ground, and up (m a second).</summary>
        public float Pace { get; private set; }
        public float Rise { get; private set; }
        /// <summary>How fast he turns just now (radians a second, + right).</summary>
        public float Turning { get; private set; }
        public float Under { get; private set; }
        public float Clearance => Altitude - Under;
        public bool Swims { get; private set; }
        /// <summary>His jets are catching a fall (0..1).</summary>
        public float Catching { get; private set; }
        /// <summary>For how long he has stood without a step, a turn or a jump (s).</summary>
        public float Stood { get; private set; }

        const float LiftSeconds = 0.4f;
        float _lift = 1f, _liftFrom, _liftRise;

        public Astronaut(Ground ground) => Ground = ground;

        /// <summary>Where a height of the ground carries him: on it, or lying in the water.</summary>
        float Floor(Vector3 up, out bool water)
        {
            water = Ground.Water(up);
            return Ground.Height(up) - (water ? Deep : 0f);
        }

        public void Stand(Vector3 up, Vector3 ahead)
        {
            Up = up.normalized;
            Ahead = (ahead - Up * Vector3.Dot(Up, ahead)).normalized;
            Under = Altitude = Floor(Up, out bool water);
            Swims = water;
            Pace = Rise = Turning = Stood = Catching = 0f;
            Going = Going.Foot;
            _lift = 1f;
        }

        /// <summary>Something throws him up: a whale's fountain, a back that rises.</summary>
        public void Throw(float rise)
        {
            if (Going == Going.Jet) { Pace = Jet.Speed * Mathf.Cos(Jet.Slope); }
            Rise = rise;
            Going = Going.Air;
        }

        /// <summary>He comes in from space, whatever side: so high up, going that way (m a second); <paramref name="head"/>: where his head pointed (diving straight down one comes out of it that way).</summary>
        public void Enter(Vector3 up, float altitude, Vector3 way, Vector3 head, bool jet)
        {
            Up = up.normalized;
            Altitude = altitude;
            float speed = way.magnitude;
            Rise = Vector3.Dot(way, Up);
            var flat = way - Up * Rise;
            Pace = flat.magnitude;
            var ahead = flat + (head - Up * Vector3.Dot(head, Up)) * Mathf.Max(0f, 0.35f * speed - Pace);
            Ahead = ahead.sqrMagnitude > 1e-6f ? ahead.normalized : Globe.Side(Up);
            Under = Mathf.Max(Floor(Up, out _), 0f);
            Turning = Stood = Catching = 0f;
            Swims = false;
            _lift = 1f;
            if (jet)
            {
                Jet.Place(Up, Ahead, Mathf.Max(Altitude, Under + Flyer.Lowest), Mathf.Clamp(speed, 10f, Flyer.Fastest));
                Jet.Slope = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(Rise / Mathf.Max(speed, 0.01f), -1f, 1f)), -0.8f, 0.8f);
                Going = Going.Jet;
                return;
            }
            Pace = Mathf.Min(Pace, 16f);
            Rise = Mathf.Max(Rise, -FallMost);
            Going = Going.Air;
        }

        public void Step(float dt, Moves m)
        {
            Deeds.Clear();
            m.Roll = Mathf.Clamp(m.Roll, -1f, 1f);
            m.Climb = Mathf.Clamp(m.Climb, -1f, 1f);
            m.Turn = Mathf.Clamp(m.Turn, -1f, 1f);
            m.Run = Mathf.Clamp01(m.Run);
            if (m.Wings && Going != Going.Jet) TakeOff();
            else if (!m.Wings && Going == Going.Jet)
            {
                Pace = Jet.Speed * Mathf.Cos(Jet.Slope);
                Rise = Mathf.Clamp(Jet.Speed * Mathf.Sin(Jet.Slope), -6f, 6f);
                Going = Going.Air;
            }
            if (Going == Going.Jet) Fly(dt, m);
            else if (Going == Going.Air) Fall(dt, m);
            else Walk(dt, m);
        }

        void TakeOff()
        {
            _lift = 0f;
            _liftFrom = Altitude;
            _liftRise = Mathf.Clamp(Rise, 0f, 6f);
            Jet.Place(Up, Ahead, Mathf.Max(Altitude, Under + Flyer.Lowest), Mathf.Max(Pace, 10f));
            Jet.Slope = 0.45f;
            Going = Going.Jet;
            Catching = Stood = 0f;
            Deeds.Add((Deed.TookOff, 1f));
        }

        void Fly(float dt, Moves m)
        {
            // the first moments go up whatever the arms do: one leaves the ground at once
            float climb = _lift < 1f ? Mathf.Max(m.Climb, 0.85f - 0.5f * _lift) : m.Climb;
            if (m.Jump) { Jet.Push(9f); Deeds.Add((Deed.Boosted, 1f)); }
            Jet.Step(dt, m.Roll, climb, Ground);
            Up = Jet.Up;
            Ahead = Jet.Ahead;
            Under = Mathf.Max(Floor(Up, out _), 0f);
            Turning = Jet.Turning;
            Pace = Jet.Speed;
            float was = Altitude;
            if (_lift < 1f)
            {
                // (the flying keeps its distance from the ground: he gets up there in his own time, not in one picture)
                _lift = Mathf.Min(1f, _lift + dt / LiftSeconds);
                float e = _lift * _lift * (3f - 2f * _lift);
                Altitude = Mathf.Max(Under, Mathf.Lerp(_liftFrom + _liftRise * _lift * LiftSeconds, Jet.Altitude, e));
            }
            else Altitude = Jet.Altitude;
            if (dt > 0f) Rise = (Altitude - was) / dt;
        }

        void Along(float metres)
        {
            float a = metres / (Ground.World.Radius + Altitude);
            var up = (Up * Mathf.Cos(a) + Ahead * Mathf.Sin(a)).normalized;
            Ahead = Ahead * Mathf.Cos(a) - Up * Mathf.Sin(a);
            Up = up;
            Ahead = (Ahead - Up * Vector3.Dot(Up, Ahead)).normalized;
        }

        /// <summary>A trunk, a wall: he slides round it.</summary>
        void Around()
        {
            float r = Ground.World.Radius;
            const float me = 0.45f;
            foreach (var s in Solids)
            {
                if (Vector3.Dot(s.up, Up) < 0.9975f || Altitude > s.top) continue;      // (some seven metres)
                var off = Up - s.up;
                float d = off.magnitude * r;
                if (d >= s.wide + me) continue;
                var ahead = Ahead;
                Up = Globe.Along(s.up, d > 0.01f ? Globe.Toward(s.up, Up) : Globe.Side(s.up), (s.wide + me) / r);
                Ahead = (ahead - Up * Vector3.Dot(Up, ahead)).normalized;
            }
        }

        void Turn(float dt, float wanted, float rate)
        {
            Turning += (wanted * rate - Turning) * (1f - Mathf.Exp(-dt / 0.09f));
            Ahead = Globe.Turned(Ahead, Up, Turning * dt).normalized;
        }

        void Walk(float dt, Moves m)
        {
            Turn(dt, m.Turn, TurnRate * (1f - 0.35f * Pace / RunPace));
            float most = Swims ? SwimPace : RunPace;
            float wanted = m.Run * most;
            // uphill is slower, never a wall
            if (Pace > 0.1f)
            {
                float ahead = Floor(Globe.Along(Up, Ahead, 1.2f / Ground.World.Radius), out _);
                wanted /= 1f + 0.9f * Mathf.Max(0f, (ahead - Under) / 1.2f);
            }
            Pace = Mathf.MoveTowards(Pace, wanted, (wanted > Pace ? 26f : 20f) * dt);
            Along(Pace * dt);
            Around();
            Under = Floor(Up, out bool water);
            if (water && !Swims && Pace > 1f) Deeds.Add((Deed.Splashed, 0.4f));
            Swims = water;
            Rise = 0f;
            Catching = 0f;
            // he stays on the ground over every bump, and steps up or down softly
            Altitude = Mathf.Abs(Altitude - Under) > 1.5f ? Under : Mathf.Max(Under - 0.3f, Altitude + (Under - Altitude) * (1f - Mathf.Exp(-dt / 0.03f)));
            Stood = Pace > 0.3f || Mathf.Abs(m.Turn) > 0.25f || m.Jump ? 0f : Stood + dt;
            if (m.Jump)
            {
                Rise = Swims ? JumpSpeed * 0.8f : JumpSpeed;
                Going = Going.Air;
                Deeds.Add((Deed.Jumped, 1f));
            }
        }

        void Fall(float dt, Moves m)
        {
            Stood = 0f;
            Turn(dt, m.Turn, TurnRate * 0.7f);
            // what carried him wears off; running legs still push a little
            float wanted = m.Run * RunPace;
            Pace = Mathf.MoveTowards(Pace, Mathf.Max(wanted, Pace > RunPace ? RunPace : Pace * 0.6f), (Pace > RunPace ? 7f : 5f) * dt);
            Along(Pace * dt);
            Around();
            Under = Floor(Up, out bool water);
            Rise = Mathf.Max(Rise - Pull * dt, -FallMost);
            float over = Altitude - Under;
            // the fastest he may fall here so that he touches down softly
            float most = Mathf.Sqrt(TouchMost * TouchMost + 2f * 9f * Mathf.Max(0f, over));
            bool caught = Rise < -most;
            if (caught) Rise = -most;
            Catching = Mathf.MoveTowards(Catching, Rise < -TouchMost - 0.6f && over < CatchFrom ? 1f : 0f, dt * 7f);
            Altitude += Rise * dt;
            if (Altitude > Under) return;
            if (Rise > 0f)
            {
                // on his way up into a hillside: it lifts him along, and slows him
                Altitude = Under;
                Pace = Mathf.MoveTowards(Pace, 0f, 30f * dt);
                return;
            }
            Deeds.Add((water ? Deed.Splashed : Deed.Landed, Mathf.Clamp01(-Rise / TouchMost)));
            Altitude = Under;
            Rise = 0f;
            Swims = water;
            Going = Going.Foot;
        }
    }
}
