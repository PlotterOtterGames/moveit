using MoveIt.Motion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MoveIt.Games.Ring
{
    /// <summary>
    /// One person boxing: their body as the camera sees it goes through <see cref="RingReader"/> into their fighter: the gloves are their hands
    /// every frame, a punch is thrown the moment it's seen and bent to where the hand goes on to. Without a camera the keys (<see cref="Keys"/>).
    /// </summary>
    public sealed class RingPlayer
    {
        public readonly int Index;
        public readonly RingReader Reader = new RingReader();
        /// <summary>"camera", "keys", "autoplay", "test" or "" (nobody yet).</summary>
        public string Source { get; private set; } = "";
        /// <summary>Not there (or only just): the bout waits.</summary>
        public bool Away { get; private set; }
        /// <summary>Punches the camera has read since the scene started (tests).</summary>
        public int CameraPunches { get; private set; }
        /// <summary>There's a camera at work.</summary>
        public bool ByCamera { get; private set; }
        public float UnseenFor => Time.unscaledTime - _seenAt;
        /// <summary>Tests: they hold this, whatever the camera or keys say.</summary>
        public FighterInput? Held;
        /// <summary>The bouts of one person are written down (<see cref="RingLog"/>, <see cref="RingPoses"/>).</summary>
        public bool Logged;
        /// <summary>A punch went its whole way, this hard.</summary>
        public System.Action<float> Punched;
        /// <summary>One is being thrown right now (its event needn't be written down again).</summary>
        public bool Asking { get; private set; }

        const float LostAfter = 0.8f, StepsInFor = 0.7f, FollowedFor = 0.3f;
        static readonly int[] Sides = { -1, 1 };
        float _seenAt = -10f, _seenSince = -1f;

        /// <summary>Where a hand that punched went next (for the punch list).</summary>
        sealed class HandsWay
        {
            public float Left, At;
            public readonly System.Text.StringBuilder Places = new System.Text.StringBuilder();
        }

        readonly HandsWay[] _ways = { new HandsWay(), new HandsWay() };

        public RingPlayer(int index) { Index = index; }

        public void Reset()
        {
            Reader.Reset();
            foreach (var w in _ways) w.Left = 0f;
        }

        public void PlaysItself(RingPerson person, RingFight fight, float dt)
        {
            Source = "autoplay";
            Away = false;
            person.Think(fight, dt);
        }

        /// <summary><paramref name="body"/>: whom the camera follows for them; <paramref name="camera"/>: there is one;
        /// <paramref name="began"/>: the bell has rung (before it punches are only counted).</summary>
        public void Read(RingFight fight, Body body, bool camera, bool began)
        {
            var me = fight.Fighters[Index];
            Away = false;
            if (Held.HasValue)
            {
                Source = "test";
                me.Input = Held.Value;
                return;
            }
            float clock = Time.unscaledTime;
            bool seen = body != null && body.IsTracking;
            ByCamera |= seen || camera;
            if (seen)
            {
                if (_seenSince < 0f || clock - _seenAt > LostAfter) _seenSince = clock;
                _seenAt = clock;
                Away = clock - _seenSince < StepsInFor;
                Source = "camera";
                double now = Time.unscaledTimeAsDouble;
                if (Reader.Read(body, now))
                {
                    if (Logged && !Away && fight.Phase != FightPhase.Over) RingPoses.Add(body, fight.Time);
                    foreach (var p in Reader.Punches) Thrown(fight, me, p, began);
                    if (Logged)
                        foreach (var m in Reader.NearMisses)
                            RingLog.Add($"{fight.Time - 0.2f,8:0.00}   ({(m.Side < 0 ? "L" : "R")} rushed, no punch: {m.Why}; from {m.From} at {m.At} sure {m.Sure:0.0})");
                    foreach (int side in Sides)
                    {
                        var g = me.Glove(side);
                        // (a punch held back while being hit goes on being the hand too)
                        if (g.Coming || g.Held) fight.Press(Index, side, Reader.Force(side), Reader.Now(side, g.Held ? g.HeldShape.Kind : g.Kind, g.Held ? g.HeldShape.Body : g.AtBody));
                        Follow(fight, side, g);
                    }
                }
                // every frame, between the camera's samples too: the gloves are the hands
                me.Input = Reader.InputAt(now, Time.unscaledDeltaTime);
                return;
            }
            if (ByCamera)
            {
                // lost for a moment: the gloves stay where they were; for longer (or nobody has come yet), the bout waits
                Source = "camera";
                Away = clock - _seenAt > LostAfter;
                if (Away && PunchKey()) ByCamera = false;
                return;
            }
            Source = "keys";
            Keys(fight, me, began);
        }

        /// <summary>The camera read a punch: its glove goes, and the punch list says when, what came of it, and (a little later) where the
        /// hand went on to.</summary>
        void Thrown(RingFight fight, Fighter me, in SeenPunch p, bool began)
        {
            CameraPunches++;
            var h = Reader.Of(p.Side);
            string how = "";
            if (Away || !began) how = " (not thrown: the bout hasn't begun)";
            else
            {
                Asking = true;
                if (!fight.Punch(Index, p.Side, new PunchShape { Kind = p.Kind, Body = p.Body, Round = p.Round }, p.Strength)) how = " (not thrown: this hand's last one is still on its way)";
                Asking = false;
                var g = me.Glove(p.Side);
                if (g.Held) how = " (held: being hit)";
                else if (g.Air) how = $" (in the air: {(fight.Phase != FightPhase.Count ? fight.Phase.ToString() : me.Boxing ? "the other is down" : "you are down")})";
            }
            string line = $"{(p.Side < 0 ? "L" : "R")} {p.Kind}{(p.Body ? " body" : "")} {p.Strength:0.00} from {h.From} at {h.Place}" +
                          $" v {h.Velocity} round {p.Round:0.0} sure {h.Sure:0.0}{(h.Doubtful ? " doubtful" : "")}{how}";
            Debug.Log(Index == 0 ? "[Ring] " + line : "[Ring] player 2: " + line);
            if (Logged) RingLog.Add($"{fight.Time,8:0.00} {line}");
            var way = _ways[p.Side < 0 ? 0 : 1];
            way.Left = FollowedFor;
            way.At = Time.unscaledTime;
            way.Places.Clear();
        }

        void Follow(RingFight fight, int side, Glove g)
        {
            var way = _ways[side < 0 ? 0 : 1];
            if (way.Left <= 0f) return;
            var h = Reader.Of(side);
            if (Logged) way.Places.Append($" ({h.Place.x:0.00},{h.Place.y:0.00},{h.Place.z:0.00}{(h.Sure < Reader.SureFrom ? "?" : "")})");
            way.Left = FollowedFor - (Time.unscaledTime - way.At);
            if (way.Left > 0f) return;
            if (Logged) RingLog.Add($"{fight.Time,8:0.00}   {(side < 0 ? "L" : "R")} went{way.Places}: {g.Kind}{(g.AtBody ? " body" : "")} {g.Strength:0.00}");
            Punched?.Invoke(g.Strength);  // (as hard as it got: first seen, every punch is light still)
        }

        bool Pressed(Key one, Key two) => Keyboard.current != null && Keyboard.current[Index == 0 ? one : two].wasPressedThisFrame;
        bool Holds(Key one, Key two) => Keyboard.current != null && Keyboard.current[Index == 0 ? one : two].isPressed;

        /// <summary>Someone plays with the keys although a camera is on.</summary>
        bool PunchKey() => Pressed(Key.F, Key.Numpad4) || Pressed(Key.J, Key.Numpad6) || Pressed(Key.R, Key.Numpad7) || Pressed(Key.U, Key.Numpad9);

        /// <summary>The gloves high before the face unless held otherwise (C held: at the chest; G: across the belly; B: both low at the waist);
        /// ← → lean, ↓ duck; F the left hand's straight, R its hook, J and U the right's (from the waist a body punch and an uppercut); Shift
        /// = a light one; the remote's OK = a right straight. A second person on the number pad: 4 6 straights, 7 9 hooks, 1 3 lean, 2 duck,
        /// 0 low.</summary>
        void Keys(RingFight fight, Fighter me, bool began)
        {
            var kb = Keyboard.current;
            var guard = RingRules.HighGuard;
            if (Index == 0 && kb != null && kb.cKey.isPressed) guard = RingRules.ChestGuard;
            if (Index == 0 && kb != null && kb.gKey.isPressed) guard = RingRules.BodyGuard;
            if (Holds(Key.B, Key.Numpad0)) guard = RingRules.LowHold;
            float lean = (Holds(Key.RightArrow, Key.Numpad3) ? 1f : 0f) - (Holds(Key.LeftArrow, Key.Numpad1) ? 1f : 0f);
            var input = FighterInput.Guard(guard);
            input.Lean = lean * RingRules.MaxLean * 0.8f;
            input.Down = Holds(Key.DownArrow, Key.Numpad2) ? 0.34f : 0f;
            me.Input = input;
            bool ok = Index == 0 && RemoteInput.Confirm;  // OK, Enter, Space
            float strength = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) ? 0.35f : 1f;
            bool low = RingRules.IsLow(guard);
            var big = low ? PunchKind.Uppercut : PunchKind.Hook;
            var small = low ? PunchKind.BodyJab : PunchKind.Straight;
            void Throw(int side, PunchKind kind, float hard)
            {
                if (began) fight.Punch(Index, side, kind, hard);
                Punched?.Invoke(hard);
            }
            if (Pressed(Key.F, Key.Numpad4)) Throw(-1, small, strength);
            if (Pressed(Key.R, Key.Numpad7)) Throw(-1, big, strength);
            if (Pressed(Key.J, Key.Numpad6)) Throw(1, small, strength);
            if (Pressed(Key.U, Key.Numpad9)) Throw(1, big, strength);
            if (ok && began && fight.Phase != FightPhase.Over) fight.Punch(Index, 1, PunchKind.Straight, 1f);
        }
    }
}
