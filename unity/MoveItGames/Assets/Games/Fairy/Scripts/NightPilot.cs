using System;
using UnityEngine;

namespace MoveIt.Games.Fairy
{
    /// <summary>
    /// Plays a night by itself: sees who is nearest to the kids, needs a moment, draws the sign that one wears, sometimes wrongly. The game plays itself with it
    /// (nobody saves anything then), and NightTests balance the nights with grown-ups and children made of it.
    /// </summary>
    public sealed class NightPilot
    {
        public string Name;
        /// <summary>Seconds until it starts on what it sees, seconds a sign takes, how often one fails, how often it catches a firefly, how long until it thinks of the clock.</summary>
        public float Sees = 0.4f, Draws = 0.5f, Fails = 0.06f, Catches = 0.7f, Remembers = 1.5f;
        public int Player;

        public static NightPilot Perfect => new NightPilot { Name = "perfect", Sees = 0.22f, Draws = 0.35f, Fails = 0.01f, Catches = 1f, Remembers = 0.6f };
        public static NightPilot Good => new NightPilot { Name = "good", Sees = 0.45f, Draws = 0.55f, Fails = 0.06f, Catches = 0.8f, Remembers = 1.5f };
        public static NightPilot Child => new NightPilot { Name = "child", Sees = 0.95f, Draws = 0.95f, Fails = 0.14f, Catches = 0.5f, Remembers = 4f };
        public static NightPilot Small => new NightPilot { Name = "small child", Sees = 1.5f, Draws = 1.3f, Fails = 0.30f, Catches = 0.3f, Remembers = 8f };

        readonly System.Random _r;
        float _clock, _fire;
        int _firefly;
        bool _tries;

        /// <summary>The shadow it draws for now (0: none), its sign, how far it has drawn it (0 .. 1).</summary>
        public int For { get; private set; }
        public Sign Sign { get; private set; }
        public float Drawn { get; private set; }

        float _wait;

        public NightPilot(int seed = 1) => _r = new System.Random(seed);

        public NightPilot With(int seed)
        {
            return new NightPilot(seed) { Name = Name, Sees = Sees, Draws = Draws, Fails = Fails, Catches = Catches, Remembers = Remembers, Player = Player };
        }

        /// <summary>Who needs a sign first: one that carries a kid off, then the nearest one.</summary>
        public static Shadow First(Night n, int player, int players)
        {
            Shadow best = null;
            float most = -99f;
            foreach (var s in n.Shadows)
            {
                if (!s.Seen) continue;
                float w = s.Doing is Doing.Takes or Doing.Carries ? 10f + Mathf.Abs(s.At.x) : 4f - Mathf.Abs(s.At.x);
                // two players begin at their own side
                if (players > 1 && (player == 0) == (s.At.x > 0f)) w -= 2.2f;
                if (w > most) { most = w; best = s; }
            }
            return best;
        }

        /// <summary>One step; true when it does something (a sign drawn, the clock blown, a firefly caught).</summary>
        public bool Step(Night n, float dt)
        {
            if (n.Now > Night.Stage.Great) { For = 0; return false; }
            if (n.ClockIsFull)
            {
                _clock += dt;
                int near = 0;
                foreach (var s in n.Shadows) if (s.Seen) near++;
                if (_clock > Remembers && (near >= 3 || _clock > Remembers + 6f && near > 0)) { _clock = 0f; For = 0; return n.Blow(Player); }
            }
            else _clock = 0f;
            var who = n.Find(For);
            if (For == 0 || who == null || !who.Seen || who.Wears != Sign)
            {
                For = 0;
                Drawn = 0f;
                who = First(n, Player, n.Players);
                if (who == null)
                {
                    // nobody there: the firefly
                    if (n.Firefly != null)
                    {
                        if (_fire <= 0f) _tries = _r.NextDouble() < Catches;
                        _fire += dt;
                        if (_tries && _fire > Sees + Draws) { _fire = 0f; return n.Catch(Player); }
                    }
                    else _fire = 0f;
                    return false;
                }
                For = who.Id;
                Sign = who.Wears;
                _wait = Sees * (0.7f + 0.6f * (float)_r.NextDouble());
                return false;
            }
            if ((_wait -= dt) > 0f) return false;
            Drawn += dt / (Draws * (0.8f + 0.4f * (float)Hard(Sign)));
            if (Drawn < 1f) return false;
            Drawn = 0f;
            For = 0;
            if (_r.NextDouble() < Fails * (0.6f + Hard(Sign))) return false;
            return n.Cast(Sign, Player) > 0;
        }

        static double Hard(Sign s) => s switch { Sign.Dash => 0, Sign.Bar => 0.1, Sign.Vee => 0.5, Sign.Roof => 0.6, Sign.Ring => 1, _ => 1.2 };
    }
}
