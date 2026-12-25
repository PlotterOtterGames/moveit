using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>A rider who isn't there: Dino's side, the title, PerfLab's autoplay, the simulated players the rules are tried on. Arms that have a speed, see a thing only so long before,
    /// miss some, shake a little.</summary>
    public sealed class RidePilot
    {
        public struct Skill
        {
            /// <summary>How fast the hands are (torso lengths a second), how long before a thing they start for it (s), how far off they land, how often one is let go by.</summary>
            public float Speed, Lead, Shake, Lets;
            public static Skill Perfect => new Skill { Speed = 9f, Lead = 0.75f, Shake = 0.03f, Lets = 0f };
            public static Skill Good => new Skill { Speed = 6f, Lead = 0.60f, Shake = 0.10f, Lets = 0.03f };
            public static Skill Child => new Skill { Speed = 4.2f, Lead = 0.50f, Shake = 0.19f, Lets = 0.12f };
            public static Skill Small => new Skill { Speed = 3.0f, Lead = 0.40f, Shake = 0.30f, Lets = 0.28f };
        }

        public Skill How;
        readonly System.Random _rnd;
        readonly Vector2[] _hand = { new Vector2(-0.50f, -0.62f), new Vector2(0.50f, -0.62f) }, _elbow = { new Vector2(-0.47f, -0.36f), new Vector2(0.47f, -0.36f) };
        float _down, _clock;
        int _group = -1;
        bool _lets;
        Vector2 _off;

        public RidePilot(int seed, Skill how) { _rnd = new System.Random(seed); How = how; }
        float R() => (float)(_rnd.NextDouble() * 2 - 1);

        /// <summary>Their pose after <paramref name="dt"/> more seconds of that ride.</summary>
        public RidePose Step(RideRun run, int seat, float dt)
        {
            double now = run.Clock;
            _clock += dt;
            var want = new Vector2[2];
            var bend = new Vector2[2];
            for (int i = 0; i < 2; i++) { want[i] = new Vector2(i == 0 ? -0.46f : 0.46f, -0.66f + 0.03f * Mathf.Sin(_clock * 1.7f + i)); bend[i] = new Vector2(i == 0 ? -0.47f : 0.47f, -0.36f); }
            float down = 0f;
            var given = new bool[2];
            for (int i = run.From; i < run.Course.Things.Count; i++)
            {
                var t = run.Course.Things[i];
                float left = (float)(t.At - now);
                if (left > How.Lead) break;
                if (!run.Takes(t, seat) || run.Done(i, seat) || left < -0.12f) continue;
                if (t.Group != _group)
                {
                    _group = t.Group;
                    _lets = _rnd.NextDouble() < How.Lets;
                    _off = new Vector2(R(), R()) * How.Shake;
                }
                if (_lets) continue;
                switch (t.Kind)
                {
                    case RideKind.Balloon:
                    {
                        int h = t.Side < 0 ? 0 : 1;
                        if (given[h]) break;
                        given[h] = true;
                        want[h] = t.Place + _off;
                        bend[h] = want[h] * 0.5f + new Vector2((h == 0 ? -1 : 1) * 0.18f, -0.04f);
                        break;
                    }
                    case RideKind.Big:
                        for (int h = 0; h < 2; h++)
                        {
                            if (run.Players == 2 && h != (seat == 0 ? 1 : 0)) continue;
                            want[h] = run.BigPlace(seat, h == 0 ? -1 : 1) + _off;
                            bend[h] = want[h] * 0.5f + new Vector2((h == 0 ? -1 : 1) * 0.2f, 0f);
                        }
                        break;
                    case RideKind.Bar:
                        if (left < Mathf.Min(0.42f, How.Lead)) down = 0.42f + _off.x * 0.6f;
                        break;
                    default:
                        for (int h = 0; h < 2; h++) { RideRun.Places(RideShape.All[t.Shape[seat]], h == 0 ? -1 : 1, out bend[h], out want[h]); want[h] += _off; bend[h] += _off * 0.7f; }
                        break;
                }
            }
            for (int h = 0; h < 2; h++)
            {
                _hand[h] = Go(_hand[h], want[h], How.Speed * dt);
                _elbow[h] = Go(_elbow[h], bend[h], How.Speed * 0.7f * dt);
            }
            _down = Mathf.MoveTowards(_down, down, dt * 3.2f);
            return new RidePose
            {
                T = now, HandL = _hand[0], HandR = _hand[1], ElbowL = _elbow[0], ElbowR = _elbow[1], SureL = true, SureR = true, Down = _down,
            };
        }

        static Vector2 Go(Vector2 a, Vector2 b, float most)
        {
            // (a hand slows down as it gets there)
            float far = Vector2.Distance(a, b);
            return far < 1e-4f ? b : Vector2.MoveTowards(a, b, Mathf.Min(most, far * 0.45f + 0.004f));
        }
    }
}
