using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Ring
{
    public enum FightPhase { Boxing, Count, BetweenRounds, Over }

    public enum FightEventKind
    {
        Thrown, Landed, Blocked, Missed, Knockdown, Count, GotUp, KnockedOut, RoundStart, RoundEnd, Decision,
    }

    public enum FightEnd { None, KnockOut, Decision, Draw }

    /// <summary>Something that happened, for the screen, the sounds and the tests.</summary>
    public struct FightEvent
    {
        public FightEventKind Kind;
        /// <summary>Who acted: the puncher, the fighter down, the winner (-1 = a draw).</summary>
        public int Fighter;
        public int Side;
        public PunchKind Punch;
        /// <summary>It landed on the body (a thrown one: it goes at the body).</summary>
        public bool Body;
        /// <summary>Damage in Wii's points (a full straight 10) and the health it took (0..1).</summary>
        public float Damage, HealthLoss, Square, Strength;
        public HitClass Class;
        public bool Counter;
        /// <summary>Thrown right after the other hand's punch landed.</summary>
        public bool InCombo;
        /// <summary>A miss that never got there: its boxer threw the other hand, or was hit.</summary>
        public bool Stopped;
        /// <summary>Thrown while nobody boxes: only a glove in the air.</summary>
        public bool Idle;
        public int Count;
        public float Time;

        public override string ToString() => Kind switch
        {
            FightEventKind.Landed => $"{Time:0.00} F{Fighter} {(Side < 0 ? "L" : "R")} {Punch} -> {(Body ? "BODY" : "HEAD")} " +
                                     $"dmg {Damage:0.0} (str {Strength:0.00}, square {Square:0.00}) -{HealthLoss:0.000} {Class}",
            FightEventKind.Thrown => $"{Time:0.00} F{Fighter} {(Side < 0 ? "L" : "R")} {Punch}{(Body ? " to the body" : "")} " +
                                     $"str {Strength:0.00}{(InCombo ? " combo" : "")}{(Idle ? " (nobody boxes)" : "")}",
            FightEventKind.Blocked => $"{Time:0.00} F{Fighter} {(Side < 0 ? "L" : "R")} {Punch} Blocked",
            FightEventKind.Missed => $"{Time:0.00} F{Fighter} {(Side < 0 ? "L" : "R")} {Punch} {(Stopped ? "Stopped" : "Missed")}",
            FightEventKind.Count => $"{Time:0.00} count {Count}",
            _ => $"{Time:0.00} {Kind} F{Fighter}",
        };
    }

    /// <summary>
    /// A bout after Wii Sports Boxing, engine-free: two <see cref="Fighter"/>s, three rounds of a minute. A glove rests where
    /// its hand is held; a jolt of that hand throws it at once (no wind-up), straight ahead at the height it was held, its
    /// kind from the jolt and that height. What it meets first decides: gloves held at its height (only while both of the
    /// other's are at rest) = a block, the head or the torso = a hit, nothing = a miss. A glove must be home again before it
    /// punches: until then asking does nothing; throwing one hand stops the other's punch on its way; a boxer who's hit can't
    /// punch for half a second. Punches that land in a row with alternate hands are a combo: full straights that home in on
    /// the other. Damage = the kind's points × the strength × how square it landed (+ the other's punch as a counter's
    /// bonus); health and stagger, knockdowns, the count, getting up and the judges are Wii's rules (docs/wii-boxing.md
    /// "Review and re-study"). Nothing here knows who plays: the camera and the computer both write a
    /// <see cref="FighterInput"/> and call <see cref="Throw"/>.
    /// </summary>
    public sealed class RingFight
    {
        public readonly Fighter[] Fighters = { new Fighter(0), new Fighter(1) };
        public FightPhase Phase { get; private set; } = FightPhase.Boxing;
        public FightEnd End { get; private set; }
        /// <summary>The winner, -1 while fighting or a draw.</summary>
        public int Winner { get; private set; } = -1;
        public int Round { get; private set; } = 1;
        public float RoundClock { get; private set; }
        /// <summary>Fight seconds since it started (stops nowhere: counts, rests and all).</summary>
        public float Time { get; private set; }
        /// <summary>The referee's count while someone is down (0 before "one").</summary>
        public int Count { get; private set; }

        public event Action<FightEvent> OnEvent;
        /// <summary>The events of the last <see cref="Step"/> (cleared at its start).</summary>
        public readonly List<FightEvent> Events = new List<FightEvent>();

        /// <summary>How fast the bout runs just now: 1, less in a slow moment after a big hit, next to nothing after a counter
        /// (Wii's, <see cref="RingRules.SlowBig"/>). A person's own gloves and body never slow down: they're the person's, and
        /// what they do in a slow moment is how it's used.</summary>
        public float TimeScale { get; private set; } = 1f;
        SlowMoment _slow;
        int _slowFrame = -1;
        float _slowAt = -10f;

        float _accumulator, _countTimer, _restLeft;
        int _eventsBefore;

        public RingFight()
        {
            foreach (var f in Fighters) f.ResetGloves();
            Emit(new FightEvent { Kind = FightEventKind.RoundStart, Count = 1, Fighter = -1 });
        }

        public Fighter Other(Fighter f) => Fighters[1 - f.Index];

        /// <summary>Both are people (two players).</summary>
        public bool People => Fighters[0].Free && Fighters[1].Free;

        /// <summary>Advances the fight by <paramref name="seconds"/> (in fixed 60 Hz frames, any rest carried over).</summary>
        public void Step(float seconds)
        {
            // what the last step did goes; what happened since (a punch thrown between steps) stays for this one
            Events.RemoveRange(0, Mathf.Min(_eventsBefore, Events.Count));
            _accumulator += Mathf.Max(0f, seconds);
            while (_accumulator >= RingRules.Frame)
            {
                _accumulator -= RingRules.Frame;
                Frame(RingRules.Frame);
            }
            _eventsBefore = Events.Count;
        }

        /// <summary>A point in one fighter's frame as the other sees it.</summary>
        public static Vector3 Across(Vector3 p) => RingRules.ToOther(p);

        /// <summary>
        /// A hand jolted (Wii's recogniser: the acceleration jumping over its recent mean): fighter
        /// <paramref name="fighter"/>'s glove on <paramref name="side"/> (-1 left, +1 right) punches, as hard as
        /// <paramref name="strength"/> (0..1) times how close together the gloves are held (at least 0.1). Its kind comes from
        /// the jolt and where that glove is held (<see cref="KindOf"/>), its height from that too. Only a glove at home
        /// punches: one still out, stuck or coming back, knocked aside by a block, or whose boxer was just hit, ignores it
        /// (Wii keeps nothing for later). Returns true if it flew.
        /// </summary>
        public bool Throw(int fighter, int side, Jolt jolt, float strength)
        {
            var f = Fighters[fighter];
            var g = f.Glove(side);
            if (Phase != FightPhase.Boxing || !f.Boxing || f.StunLeft > 0f || g.State != PunchState.Ready || g.KnockLeft > 0f) return false;

            float share = f.ComboShare(side);
            g.Kind = KindOf(f, side, jolt);
            g.Jolt = jolt;
            g.Strength = Mathf.Clamp(strength * f.Together, RingRules.MinStrength, 1f);
            g.Lone = g.Kind == PunchKind.Straight && share <= 0f;
            g.Damage = RingRules.Of(g.Kind).Damage;
            if (g.Lone)
            {
                if (side == f.Dominant) g.Damage *= RingRules.LoneStraight;
                else
                {
                    g.Kind = PunchKind.Jab;
                    g.Damage = RingRules.Of(PunchKind.Jab).Damage;
                }
            }
            g.Homing = share;
            g.Landed = g.Wasted = false;
            g.Progress = 0f;
            Aim(f, g);
            g.State = PunchState.Out;
            g.Punches++;
            g.Serial = ++f.LastSerial;
            g.ThrownAt = Time;
            f.Thrown++;
            Emit(new FightEvent
            {
                Kind = FightEventKind.Thrown, Fighter = f.Index, Side = side, Punch = g.Kind, Body = g.To.y < BodyBelow,
                Strength = g.Strength, InCombo = share > 0f,
            });
            // throwing one hand stops the other's punch on its way (Wii), and with it the combo
            var other = f.Glove(-side);
            if (other.State == PunchState.Out) StopPunch(f, other);
            return true;
        }

        /// <summary>
        /// A person's hand punches (<see cref="Fighter.Free"/>): its glove, which is where the hand is, is carried ahead to the
        /// other, still going wherever the hand goes across and up. <paramref name="strength"/> 0..1 is the hand's speed (call
        /// <see cref="Press"/> as it grows). It always flies, unless that glove is on its way already: a person who punches must see
        /// a punch. Just hit, it flies as soon as that's over (<see cref="Glove.Held"/>); while nobody boxes it's only a glove in the
        /// air (<see cref="Glove.Air"/>).
        /// </summary>
        public bool Punch(int fighter, int side, PunchKind kind, float strength) =>
            Punch(fighter, side, new PunchShape { Kind = kind, Body = kind == PunchKind.BodyJab, Round = kind == PunchKind.Hook ? 0.6f : 0f }, strength);

        public bool Punch(int fighter, int side, PunchShape shape, float strength)
        {
            var f = Fighters[fighter];
            var g = f.Glove(side);
            if (g.State == PunchState.Out) return false;
            g.Held = OnNow && f.StunLeft > 0f;
            g.HeldShape = shape;
            g.HeldStrength = strength;
            if (!g.Held) Launch(f, g, shape, strength);
            return true;
        }

        /// <summary>Both are up and the round runs.</summary>
        bool OnNow => Phase == FightPhase.Boxing && Fighters[0].Boxing && Fighters[1].Boxing;

        void Launch(Fighter f, Glove g, PunchShape shape, float strength)
        {
            g.Held = false;
            g.Air = !OnNow;
            g.Short = g.Air ? 1f : 0f;
            float share = g.Air ? 0f : f.ComboShare(g.Side);
            g.Homing = share;
            Take(f, g, shape);
            g.Bend = g.BendTo;
            g.Lift = g.LiftTo;
            g.Low = g.LowTo;
            g.Strength = Mathf.Clamp(strength, RingRules.MinStrength, 1f);
            g.Progress = 0f;
            g.From = g.Position;
            var o = Other(f);
            // where it stands, not where the last hit threw it (added as the punch flies): only a move of its own is a dodge
            g.HeadX = -o.Lean;
            g.HeadY = o.Head.y - o.HeadOff.y - o.BodyOff.y;
            g.BodyX = -o.Lean * 0.75f;
            g.To = new Vector3(g.HeadX, g.AtBody ? RingRules.TorsoHigh : g.HeadY, RingRules.Reach);
            g.Landed = g.Wasted = false;
            g.State = PunchState.Out;
            g.ThrownAt = Time;
            if (!g.Air)
            {
                g.Punches++;
                g.Serial = ++f.LastSerial;
                f.Thrown++;
            }
            Emit(new FightEvent
            {
                Kind = FightEventKind.Thrown, Fighter = f.Index, Side = g.Side, Punch = g.Kind, Body = g.AtBody,
                Strength = g.Strength, InCombo = share > 0f, Idle = g.Air,
            });
        }

        /// <summary>A person's punch is this (as it sets off, and again as more of it is seen).</summary>
        static void Take(Fighter f, Glove g, PunchShape shape)
        {
            bool round = shape.Kind == PunchKind.Hook, up = shape.Kind == PunchKind.Uppercut;
            g.AtBody = shape.Body || shape.Kind == PunchKind.BodyJab;
            SetKind(f, g, round || up ? shape.Kind : g.AtBody ? PunchKind.BodyJab : PunchKind.Straight, g.Homing);
            g.BendTo = round ? 1f : up ? 0f : Mathf.Clamp01(shape.Round) * RingRules.StraightBends;
            g.Wide = Mathf.Lerp(RingRules.FreeHookOut, RingRules.FreeHookWidest, shape.Round);
            g.LiftTo = up ? 1f : 0f;
            g.LowTo = g.AtBody ? 1f : 0f;
        }

        /// <summary>A person's punch: on its own a straight, to the face or the body, counts half (the weaker hand's is a jab);
        /// right after the other hand's landed, in full.</summary>
        static void SetKind(Fighter f, Glove g, PunchKind kind, float share)
        {
            bool straight = kind == PunchKind.Straight || kind == PunchKind.BodyJab || kind == PunchKind.Jab;
            g.Lone = straight && share <= 0f;
            g.Damage = straight
                ? RingRules.Of(PunchKind.Straight).Damage * (g.Lone ? RingRules.LoneStraight : 1f)
                : RingRules.Of(kind).Damage;
            g.Kind = kind == PunchKind.Straight && g.Lone && g.Side != f.Dominant ? PunchKind.Jab : kind;
        }

        /// <summary>The hand while its punch is on its way: quicker (it hits harder), and in the first part of it what it looks like
        /// now (<paramref name="shape"/>: a camera sees an uppercut come up, or a punch go low, only ~60 ms after it set off). The
        /// glove bends to it.</summary>
        public void Press(int fighter, int side, float strength, PunchShape? shape = null)
        {
            var f = Fighters[fighter];
            var g = f.Glove(side);
            if (g.Held)
            {
                g.HeldStrength = Mathf.Max(g.HeldStrength, strength);
                if (shape.HasValue) g.HeldShape = shape.Value;
            }
            if (g.State != PunchState.Out) return;
            g.Strength = Mathf.Clamp(Mathf.Max(g.Strength, strength), RingRules.MinStrength, 1f);
            if (shape.HasValue && g.Progress <= RingRules.FreeListens) Take(f, g, shape.Value);
        }

        /// <summary>Where a free glove's punch is at <paramref name="u"/> (0..1) of its way. It starts where the hand is and ends
        /// at the other, head or body, the way its kind goes: a straight ahead; a swing out beside the other, then in; an uppercut
        /// low, then up. In between as much of each as the glove bends and lifts just now. It follows a boxer a hit has thrown
        /// back.</summary>
        static Vector3 FreeAt(Fighter f, Glove g, Fighter o, float u)
        {
            var hand = f.RestOf(g.Side);
            var thrown = o.HeadOff + o.BodyOff;
            float headX = g.HeadX - thrown.x, headY = g.HeadY + thrown.y, headZ = RingRules.Distance - RingRules.HeadZ - Mathf.Min(0f, thrown.z);
            float bodyZ = RingRules.Distance - Mathf.Min(0f, o.BodyOff.z);
            float x = Mathf.Lerp(headX, g.BodyX - o.BodyOff.x, g.Low), from = Mathf.Min(g.From.z, RingRules.Reach);
            float draw = RingRules.FreeAssist * Mathf.Pow(u, RingRules.FreeDraw);

            float bow = g.Side * 0.05f * Mathf.Sin(Mathf.PI * u);  // out on its own side a little, as arms do
            var at = new Vector3(Mathf.Lerp(hand.x, x, draw) + bow,
                Mathf.Lerp(hand.y, Mathf.Lerp(headY - 0.02f, Mathf.Clamp(hand.y, o.TorsoLow.y, o.TorsoHigh.y), g.Low), draw),
                Mathf.Lerp(from, headZ - RingRules.Distance + RingRules.HeadZ + RingRules.Reach, Mathf.Pow(u, RingRules.FreeSnap)));
            if (g.Bend > 0f)
            {
                float y = Mathf.Lerp(headY, o.TorsoLow.y + 0.16f, g.Low);
                at = Vector3.Lerp(at, new Vector3(
                    Mathf.Lerp(Mathf.Lerp(hand.x, x + g.Side * g.Wide, Smooth(u / 0.5f)), x, Smooth((u - 0.62f) / 0.38f)),
                    Mathf.Lerp(hand.y, y, Smooth(u / 0.6f)),
                    Mathf.Lerp(from, Mathf.Lerp(headZ, bodyZ - 0.02f, g.Low), Mathf.Pow(Mathf.Min(1f, u / 0.82f), 1.6f))), g.Bend);
            }
            if (g.Lift > 0f)
            {
                float low = Mathf.Min(hand.y, RingRules.TorsoLow + Mathf.Lerp(0.02f, -0.12f, g.Low));
                // up close before the belly, then in under the chin (a head thrown back is further than the belly: straight at it,
                // the glove ran into the belly on its way up)
                float before = bodyZ - RingRules.TorsoRadius - RingRules.GloveRadius - 0.015f;
                float chin = Mathf.Lerp(Mathf.Min(before, headZ - RingRules.HeadRadius - RingRules.GloveRadius + 0.02f),
                    headZ - RingRules.HeadRadius - RingRules.GloveRadius + 0.02f, Smooth((u - 0.8f) / 0.2f));
                float under = Mathf.Lerp(chin, before + 0.055f, g.Low);
                at = Vector3.Lerp(at, new Vector3(Mathf.Lerp(hand.x, x, draw),
                    Mathf.Lerp(Mathf.Lerp(hand.y, low, Smooth(u / 0.4f)), Mathf.Lerp(headY, o.TorsoLow.y + 0.2f, g.Low), Smooth((u - 0.5f) / 0.5f)),
                    Mathf.Lerp(from, under, Mathf.Pow(Mathf.Min(1f, u / 0.75f), 1.5f))), g.Lift);
            }
            if (o.Boxing) at.z = Mathf.Lerp(at.z, Mathf.Lerp(from, at.z, RingRules.AirReach), g.Short);
            return at;
        }

        static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>The kind a jolt becomes: from a glove held high or at the chest a normal jolt is a straight (a jab from the
        /// weaker hand outside a combo: <see cref="Throw"/>) and a big one a hook; from a glove held low a normal jolt is a
        /// body jab and a big one an uppercut.</summary>
        public static PunchKind KindOf(Fighter f, int side, Jolt jolt)
        {
            bool low = RingRules.IsLow(f.Input.Held(side));
            if (jolt == Jolt.Big) return low ? PunchKind.Uppercut : PunchKind.Hook;
            return low ? PunchKind.BodyJab : PunchKind.Straight;
        }

        /// <summary>A punch that ends lower than this goes at the body.</summary>
        const float BodyBelow = 1.45f;

        /// <summary>
        /// The punch's way in its fighter's frame: from the glove straight ahead of the puncher's middle (both hands come in
        /// to it), at the height its glove was held, to a fixed reach. In a combo it's drawn toward the nearest of the other's
        /// head, chest and belly, as much as there is left of the combo's time: the quicker the second punch, the surer. The
        /// way is fixed as it's thrown: a head that moves after that is missed.
        /// </summary>
        void Aim(Fighter f, Glove g)
        {
            var from = g.Position;
            var to = new Vector3(f.Shoulders.x, RingRules.TargetHeight(g.Kind, f.Input.Held(g.Side).y), RingRules.Reach);
            if (g.Homing > 0f)
            {
                var o = Other(f);
                var best = Across(o.Head);
                foreach (var p in new[] { Across(o.TorsoHigh), Across(o.TorsoLow) })
                    if (Aside(p - from) < Aside(best - from)) best = p;
                to = Vector3.Lerp(to, new Vector3(best.x, best.y, RingRules.Reach), g.Homing);
            }
            g.From = from;
            g.To = to;
            g.Swing = g.Kind switch
            {
                PunchKind.Hook => new Vector3(g.Side * RingRules.HookSwing, 0f, 0f),
                PunchKind.Uppercut => new Vector3(0f, -RingRules.UppercutDip, 0f),
                _ => Vector3.zero,
            };
        }

        static float Aside(Vector3 v) => new Vector2(v.x, v.y).magnitude;

        void StopPunch(Fighter f, Glove g)
        {
            Stop(f, g, RingRules.MissHoldFrames, RingRules.BackMissed);
            f.EndCombo();
            f.Missed++;
            Emit(new FightEvent { Kind = FightEventKind.Missed, Fighter = f.Index, Side = g.Side, Punch = g.Kind, Stopped = true });
        }

        /// <summary>Slows the bout for a moment (a counter's takes over from a big hit's; nothing shorter does from a
        /// counter's).</summary>
        void Slow(SlowMoment moment)
        {
            if (_slowFrame >= 0 && _slow.To < moment.To) return;
            _slow = moment;
            _slowFrame = 0;
        }

        void Frame(float real)
        {
            Time += real;
            if (_slowFrame >= 0)
            {
                TimeScale = _slow.At(_slowFrame);
                if (++_slowFrame > _slow.Frames) { _slowFrame = -1; TimeScale = 1f; }
            }
            float dt = real * TimeScale;
            foreach (var f in Fighters) Body(f, dt, f.Free ? real : dt);
            for (int k = 0; k < RingRules.SubSteps; k++)
                foreach (var f in Fighters)
                {
                    float h = (f.Free ? real : dt) / RingRules.SubSteps;
                    Fly(f, f.Left, h);
                    Fly(f, f.Right, h);
                }

            switch (Phase)
            {
                case FightPhase.Boxing:
                    RoundClock += dt;
                    if (RoundClock >= RingRules.RoundSeconds) EndRound();
                    break;
                case FightPhase.Count:
                    CountFrame(dt);
                    break;
                case FightPhase.BetweenRounds:
                    _restLeft -= dt;
                    if (_restLeft <= 0f) StartRound(Round + 1);
                    break;
            }
        }

        /// <summary>A fighter's body this frame: the lean at its speed, where hits throw it, the resting gloves following their
        /// hands, gloves on their way back, timers, the combo running out, the stagger draining once left alone.
        /// <paramref name="own"/>: the time for what its hands and body do themselves (a person's never slows).</summary>
        void Body(Fighter f, float dt, float own)
        {
            bool upright = f.Boxing;
            float lean = upright ? Mathf.Clamp(f.Input.Lean, -RingRules.MaxLean, RingRules.MaxLean) : 0f;
            float back = upright ? Mathf.Clamp(f.Input.Back, 0f, RingRules.MaxBack) : 0f;
            float down = upright ? Mathf.Clamp(f.Input.Down, 0f, RingRules.MaxDown) : 0f;
            f.Lean = Mathf.MoveTowards(f.Lean, lean, RingRules.LeanSpeed * own);
            f.Back = Mathf.MoveTowards(f.Back, back, RingRules.BackSpeed * own);
            f.Down = Mathf.MoveTowards(f.Down, down, RingRules.DownSpeed * own);
            f.Turn = Mathf.Lerp(f.Turn, f.Free ? f.Input.Turn : TurnOf(f), 1f - Mathf.Exp(-16f * own));

            float rise = 1f - Mathf.Exp(-RingRules.KnockRise * dt);
            f.HeadOff = Vector3.Lerp(f.HeadOff, f.HeadTo, rise);
            f.BodyOff = Vector3.Lerp(f.BodyOff, f.BodyTo, rise * 0.7f);
            f.GlovesOff = Vector3.Lerp(f.GlovesOff, f.GlovesTo, rise);
            f.GlovesApart = Mathf.Lerp(f.GlovesApart, f.ApartTo, rise);
            f.HeadTo *= Mathf.Exp(-dt / RingRules.HeadKnockFades);
            f.BodyTo *= Mathf.Exp(-dt / RingRules.BodyKnockFades);
            f.GlovesTo *= Mathf.Exp(-dt / RingRules.GlovesKnockFades);
            f.ApartTo *= Mathf.Exp(-dt / RingRules.GlovesKnockFades);
            f.StunLeft = Mathf.Max(0f, f.StunLeft - own);  // (a person's hands don't slow down, nor does their wait)
            if (f.StunLeft <= 0f || !OnNow)
                foreach (var g in f.Gloves)
                    if (g.Held) Launch(f, g, g.HeldShape, g.HeldStrength);
            if (f.Combo > 0)
            {
                f.ComboLeft -= dt;
                if (f.ComboLeft <= 0f) f.EndCombo();
            }

            float follow = 1f - Mathf.Exp(-RingRules.GloveFollow * dt);
            foreach (var g in f.Gloves)
            {
                g.KnockLeft = Mathf.Max(0f, g.KnockLeft - dt);
                var rest = f.RestOf(g.Side);
                var was = g.Position;
                if (f.Free)
                {
                    FreeHand(f, g, rest, own);
                    g.Velocity = g.State == PunchState.Out ? g.Velocity : (g.Position - was) / own;
                    continue;
                }
                switch (g.State)
                {
                    case PunchState.Ready:
                        g.Position = Vector3.Lerp(g.Position, rest, follow);
                        g.Velocity = (g.Position - was) / dt;
                        break;
                    case PunchState.OnTarget:
                        g.HoldLeft -= dt;
                        if (g.HoldLeft <= 0f) g.Return();
                        break;
                    case PunchState.Back:
                        g.Progress -= g.BackSpeed * RingRules.Of(g.Kind).Back / RingRules.BackSeconds * dt;
                        if (g.Progress <= 0f)
                        {
                            g.Progress = 0f;
                            g.State = PunchState.Ready;
                            g.Position = rest;
                        }
                        else g.Position = Vector3.Lerp(rest, g.BackFrom, Ease(g.Progress / g.BackProgress));
                        g.Velocity = (g.Position - was) / dt;
                        break;
                }
            }

            if (f.FramesSinceHit < 100000) f.FramesSinceHit++;
            if (f.Boxing && f.Stagger > 0f)
            {
                float ramp = 1f - Mathf.Pow(RingRules.StaggerRamp, f.FramesSinceHit);
                f.Stagger = Mathf.Max(0f, f.Stagger - RingRules.StaggerDrain * ramp * dt * RingRules.FrameRate);
            }
        }

        /// <summary>How far the computer's shoulders are turned: into its punches, away as it draws back.</summary>
        static float TurnOf(Fighter f)
        {
            float turn = 0f;
            foreach (var g in f.Gloves)
            {
                if (g.State == PunchState.Ready) continue;
                float out_ = g.State == PunchState.Back ? g.Progress : Mathf.Min(1f, g.Progress * 1.3f);
                turn += g.Side * (g.Kind == PunchKind.Hook ? 55f : 35f) * out_;
            }
            return f.Tell != 0 ? turn - f.Tell * 40f * Smooth(f.TellAt / 0.5f) : turn;
        }

        /// <summary>A free glove that isn't on its way: at its hand (across and up always; ahead it comes back from a punch).</summary>
        static void FreeHand(Fighter f, Glove g, Vector3 rest, float dt)
        {
            if (g.State == PunchState.Out) return;
            if (g.State == PunchState.OnTarget)
            {
                g.HoldLeft -= dt;
                float left = g.HoldFull > 0f ? Mathf.Clamp01(g.HoldLeft / g.HoldFull) : 0f;
                g.Position = g.EndedAt + g.Follow * (1f - left * left);
                if (g.HoldLeft > 0f) return;
                g.Return();
            }
            if (g.State == PunchState.Back)
            {
                g.Progress -= g.BackProgress * dt / RingRules.FreeBack;
                if (g.Progress > 0f)
                {
                    g.Position = Vector3.Lerp(rest, g.BackFrom, Ease(g.Progress / g.BackProgress));
                    return;
                }
                g.Progress = 0f;
                g.State = PunchState.Ready;
            }
            // (the camera's reader already smooths the hand: only a glove knocked aside or standing far off glides)
            float off = (g.Position - rest).magnitude;
            g.Position = g.KnockLeft > 0f || off > 0.25f ? Vector3.Lerp(g.Position, rest, 1f - Mathf.Exp(-24f * dt)) : rest;
        }

        static float Ease(float t) => t * t * (3f - 2f * t);

        /// <summary>One sub-step of a punch on its way: along its path, then whatever it touches.</summary>
        void Fly(Fighter f, Glove g, float h)
        {
            if (g.State != PunchState.Out || Phase != FightPhase.Boxing && !f.Free) return;
            var info = RingRules.Of(g.Kind);
            float speed = info.Out / RingRules.OutSeconds *
                          (RingRules.SpeedAtWeakest + (1f - RingRules.SpeedAtWeakest) * g.Strength);
            if (f.Free)
                speed = 1f / (Mathf.Lerp(RingRules.FreeOutWeak, RingRules.FreeOutStrong, g.Strength) *
                              (g.Kind == PunchKind.Hook || g.Kind == PunchKind.Uppercut ? RingRules.FreeRound : 1f));
            var before = g.Position;
            g.Progress = Mathf.Min(1f, g.Progress + speed * h);
            if (f.Free)
            {
                float turn = 1f - Mathf.Exp(-RingRules.FreeTurns * h);
                g.Bend = Mathf.Lerp(g.Bend, g.BendTo, turn);
                g.Lift = Mathf.Lerp(g.Lift, g.LiftTo, turn);
                g.Low = Mathf.Lerp(g.Low, g.LowTo, turn);
                g.Short = Mathf.Lerp(g.Short, g.Air ? 1f : 0f, turn);
            }
            g.Position = f.Free ? FreeAt(f, g, Other(f), g.Progress) : g.PathAt(g.Progress);
            g.Velocity = h > 0f ? (g.Position - before) / h : Vector3.zero;

            var o = Other(f);
            if (!g.Air && o.Boxing && Touch(f, g, o)) return;
            if (g.Progress >= 1f)
            {
                if (g.Air)
                {
                    g.EndFree(0f, true);
                    return;
                }
                Stop(f, g, RingRules.MissHoldFrames, RingRules.BackMissed);
                g.Wasted = true;
                f.EndCombo();
                f.Missed++;
                Emit(new FightEvent { Kind = FightEventKind.Missed, Fighter = f.Index, Side = g.Side, Punch = g.Kind });
            }
        }

        static void Stop(Fighter f, Glove g, float holdFrames, float back, float damage = 0f, bool goesOn = true)
        {
            if (f.Free) g.EndFree(damage, goesOn);
            else g.End(holdFrames, back);
        }

        bool Touch(Fighter f, Glove g, Fighter o)
        {
            float glove = RingRules.GloveRadius;
            // gloves in the way stop it, but only a guard: both of the other's gloves at rest. Nothing stops an uppercut.
            if (g.Kind != PunchKind.Uppercut)
                foreach (var og in o.Gloves)
                    if (o.Guards(og) && Meets(g.Position - Across(og.Position), o.Free, glove))
                    {
                        Block(f, g, o, og);
                        return true;
                    }
            // closed up: whatever would meet the head or the body meets the nearer glove
            if (o.Shell && o.StunLeft <= 0f && g.Kind != PunchKind.Uppercut)
            {
                var body = Closest(Across(o.TorsoLow), Across(o.TorsoHigh), g.Position);
                if ((g.Position - Across(o.Head)).sqrMagnitude < Sq(glove * 2f + RingRules.HeadRadius) ||
                    (g.Position - body).sqrMagnitude < Sq(glove * 2f + RingRules.TorsoRadius))
                {
                    var og = o.Glove(Across(g.Position).x < o.Lean ? -1 : 1);
                    og.Position = Across(g.Position) + new Vector3(0f, 0f, -glove);
                    Block(f, g, o, og);
                    return true;
                }
            }
            var head = Across(o.Head);
            if ((g.Position - head).sqrMagnitude < Sq(glove + RingRules.HeadRadius) && Land(f, g, o, head, false)) return true;
            var near = Closest(Across(o.TorsoLow), Across(o.TorsoHigh), g.Position);
            return (g.Position - near).sqrMagnitude < Sq(glove + RingRules.TorsoRadius) && Land(f, g, o, near, true);
        }

        static bool Meets(Vector3 d, bool free, float glove)
        {
            if (free)
            {
                d.x *= RingRules.FreeGuardWide;
                d.y *= RingRules.FreeGuardTall;
            }
            return d.sqrMagnitude < 4f * glove * glove;
        }

        void Block(Fighter f, Glove g, Fighter o, Glove og)
        {
            var dir = g.Velocity.sqrMagnitude > 1e-6f ? g.Velocity.normalized : Vector3.forward;
            float damage = g.Damage * g.Strength * ShareOf(g.Kind == PunchKind.Hook ? 1f : RingRules.BlockSquare);
            Stop(f, g, RingRules.HoldFramesPerDamage * damage, RingRules.BackBlocked, goesOn: false);
            g.Progress = Mathf.Max(g.Progress, RingRules.BlockedAt);
            g.Wasted = true;
            f.EndCombo();
            og.Position += new Vector3(-dir.x, dir.y, -dir.z) * RingRules.BlockKnock;  // in the blocker's frame
            og.KnockLeft = RingRules.BlockKnockSeconds;
            if (f.Free) g.Follow = dir * -0.1f;  // it bounces off
            // both are pushed back a little
            o.BodyTo += new Vector3(0f, 0f, -RingRules.BlockPush * (0.4f + 0.6f * g.Strength));
            f.BodyTo += new Vector3(0f, 0f, -RingRules.BlockPush * 0.6f);
            o.EndCombo();
            o.Blocks++;
            Emit(new FightEvent
            {
                Kind = FightEventKind.Blocked, Fighter = f.Index, Side = g.Side, Punch = g.Kind, Body = f.Free ? g.AtBody : g.To.y < BodyBelow,
                Strength = g.Strength,
            });
        }

        /// <summary>How squarely the glove meets a surface round <paramref name="centre"/>, seen from above: 0 = it slides
        /// past, 1 = square.</summary>
        static float Squareness(Glove g, Vector3 centre)
        {
            var dir = new Vector2(g.Velocity.x, g.Velocity.z);
            var normal = new Vector2(g.Position.x - centre.x, g.Position.z - centre.z);
            if (dir.sqrMagnitude < 1e-8f || normal.sqrMagnitude < 1e-8f) return 1f;
            float cosine = -Vector2.Dot(dir.normalized, normal.normalized);
            float square = Mathf.InverseLerp(RingRules.GrazeCosine, RingRules.SquareCosine, cosine);
            return g.Kind == PunchKind.Uppercut ? Mathf.Min(square, RingRules.UppercutSquare) : square;
        }

        /// <summary>How squarely a free glove lands: by how far aside of the middle it meets it (its own way there is the hand's,
        /// from anywhere).</summary>
        static float FreeSquareness(Glove g, Vector3 centre)
        {
            if (g.Kind == PunchKind.Hook || g.Kind == PunchKind.Uppercut) return 1f;
            var normal = new Vector2(g.Position.x - centre.x, g.Position.z - centre.z);
            if (normal.sqrMagnitude < 1e-8f) return 1f;
            return Mathf.Max(0.4f, Mathf.InverseLerp(0.45f, 0.9f, -normal.normalized.y));
        }

        static float ShareOf(float square) => Mathf.Lerp(RingRules.LeastSquare, 1f, square);

        /// <summary>The glove meets the head or the torso: false if it only slides past.</summary>
        bool Land(Fighter f, Glove g, Fighter o, Vector3 centre, bool body)
        {
            float square = f.Free ? FreeSquareness(g, centre) : Squareness(g, centre);
            if (square <= 0f) return false;

            // a counter: the other's own last punch is past half its way or still stuck at its end, and it wasn't just hit (for
            // a person any time its glove is away, unless that punch landed)
            var theirs = o.Last;
            bool counter = o.StunLeft <= 0f && (theirs.Phase >= RingRules.CounterFrom && theirs.Phase < 2f ||
                f.Free && !o.Free && theirs.Phase >= RingRules.CounterFrom && !theirs.Landed);
            float bonus = counter ? Mathf.Max(theirs.Damage * theirs.Strength, f.Free ? RingRules.FreeCounterLeast : 0f) : 0f;
            float damage = g.Damage * g.Strength * ShareOf(square) + bonus;
            // behind its punch it rolls with whatever isn't big
            bool rolls = o.Committed && f.Free && !counter && damage <= RingRules.BigFrom;
            if (rolls) damage *= RingRules.Rolled;
            float hand = g.Side == f.Dominant ? 1f : RingRules.WeakHandShare;
            float full = damage * RingRules.HealthPerDamage * hand * (!f.Free ? 1f : o.Free ? RingRules.PeopleDamage : RingRules.FreeDamage);
            full *= f.Hurts / o.Tough;
            if (o.Free && !f.Free && g.Strength > 0f) full *= Mathf.Lerp(RingRules.LeastHurt, 1f, g.Strength) / g.Strength;
            float loss = full * (!body ? 1f : f.Free ? RingRules.FreeBodyShare : RingRules.BodyShare);

            o.Stagger = Mathf.Min(1f, o.Stagger + Mathf.Min(RingRules.StaggerMaxPerHit, RingRules.StaggerPerHealth * full * (!f.Free ? 1f : o.Free ? RingRules.PeopleStagger : RingRules.FreeStagger)));
            o.FramesSinceHit = 0;
            o.HitsTaken++;
            o.LastHit = g.Kind;
            o.LastHitBody = body;
            Knock(g, o, damage, body);
            g.Landed = true;
            f.Landed++;
            Stop(f, g, RingRules.HoldFramesPerDamage * damage, RingRules.BackLanded, damage);
            f.LandedWith(g.Side);

            var size = RingRules.ClassOf(damage, counter, g.Lone);
            // the hit stops the other's punch on its way and keeps it from punching a while (more hits don't add to that); one
            // that's committed to its punch shrugs off all but a big one, or one that meets it halfway
            if (!rolls)
            {
                foreach (var og in o.Gloves)
                    if (og.State == PunchState.Out && !o.Free) StopPunch(o, og);  // (a person's hand is on its way all the same)
                o.EndCombo();
                if (o.StunLeft <= 0f)
                    o.StunLeft = o.Free ? RingRules.FreeHitSeconds : f.Free ? RingRules.HitByFreeSeconds[(int)size] * o.Shaken : RingRules.HitSeconds;
            }

            // (between two people only a counter's, and only as slow as a big hit's: four hands that never slow down would box on in it)
            if ((size == HitClass.Counter || size == HitClass.Big && !People) && Time - _slowAt > RingRules.SlowEvery)
            {
                _slowAt = Time;
                Slow(size == HitClass.Counter && !People ? RingRules.SlowCounter : RingRules.SlowBig);
            }
            Emit(new FightEvent
            {
                Kind = FightEventKind.Landed, Fighter = f.Index, Side = g.Side, Punch = g.Kind, Body = body, Damage = damage,
                HealthLoss = loss, Square = square, Strength = g.Strength, Class = size,
                Counter = counter, InCombo = g.Homing > 0f,
            });

            // a punch that would empty the gauge but is too small to knock down takes next to nothing
            if (o.Health - loss <= 0f && loss < RingRules.KnockdownMinimum) loss = RingRules.TooSmallLoss;
            float lost = Mathf.Min(loss, o.Health);
            o.Health -= lost;
            o.LostInRound[Round - 1] += lost;
            if (o.Health <= 1e-6f)
            {
                o.FallWay = WayOf(g.Kind, g.Side);
                o.FallForce = 1f + 4f * o.Stagger;
                Knockdown(o);
            }
            return true;
        }

        /// <summary>The way a landed punch pushes, in the frame of the boxer it hit: a straight back, a hook across to its far
        /// side, an uppercut up.</summary>
        public static Vector3 WayOf(PunchKind kind, int side) => kind switch
        {
            PunchKind.Hook => new Vector3(side, 0.06f, -0.4f),
            PunchKind.Uppercut => new Vector3(side * 0.12f, 0.6f, -0.7f),
            _ => new Vector3(side * 0.22f, 0.04f, -1f),
        };

        /// <summary>A hit throws the boxer it meets: the head along the punch (one on the body bends it forward over the glove),
        /// the body after it, the gloves up and away from the guard (a person's stay their hands).</summary>
        static void Knock(Glove g, Fighter o, float damage, bool body)
        {
            float d = Mathf.Min(damage, RingRules.KnockDamageMost);
            var way = WayOf(g.Kind, g.Side);
            var flat = new Vector3(way.x, 0f, way.z);
            float head = RingRules.HeadKnock + RingRules.HeadKnockPer * d, push = RingRules.BodyKnock + RingRules.BodyKnockPer * d;
            o.HeadTo = Vector3.ClampMagnitude(o.HeadTo + (body ? new Vector3(0f, -0.5f, 0.75f) * head * 0.6f : way * head), RingRules.MostHeadKnock);
            o.BodyTo = Vector3.ClampMagnitude(o.BodyTo + flat * (body ? push * 1.6f : push), RingRules.MostBodyKnock);
            if (body && g.Kind == PunchKind.Uppercut && g.AtBody) o.BodyTo.y += push * 0.7f;  // lifted off its heels
            if (o.Free || o.Committed) return;
            float gloves = RingRules.GlovesKnock + RingRules.GlovesKnockPer * d;
            // (a hook drags them along and down, an uppercut bursts up between them)
            var along = g.Kind == PunchKind.Hook ? new Vector3(g.Side * 0.7f, -0.9f, -0.1f)
                : g.Kind == PunchKind.Uppercut ? new Vector3(0f, -0.3f, 0f)
                : body ? new Vector3(0f, -0.7f, 0.1f) : new Vector3(0f, 1f, -0.9f);
            o.GlovesTo = Vector3.ClampMagnitude(o.GlovesTo + along * gloves, RingRules.MostGlovesKnock);
            if (!body) o.ApartTo = Mathf.Min(RingRules.MostGlovesApart, o.ApartTo + gloves * (g.Kind == PunchKind.Uppercut ? 1f : 0.6f));
        }

        void Knockdown(Fighter o)
        {
            o.Health = 0f;
            o.State = FighterState.Down;
            o.Knockdowns++;
            Other(o).KnockdownsScored++;
            o.GetUpAt = 2f * (4f * o.Stagger + o.Knockdowns * (People ? RingRules.PeopleDowns : 1f));
            StopGloves();
            Slow(RingRules.SlowDown);
            Phase = FightPhase.Count;
            Count = 0;
            _countTimer = -RingRules.CountAfter;
            Emit(new FightEvent { Kind = FightEventKind.Knockdown, Fighter = o.Index });
        }

        /// <summary>The boxing stops: the computer's gloves come home; a person's finish what their hands are doing, for nothing.</summary>
        void StopGloves()
        {
            foreach (var f in Fighters)
            foreach (var g in f.Gloves)
            {
                if (!f.Free && g.Punching) g.Return();
                if (f.Free && g.State == PunchState.Out) g.Air = true;
            }
        }

        /// <summary>The referee's count: a number every 50 frames. The one down gets up as soon as the running count passes its
        /// number (2 = on "two", 2.5 = halfway to "three"); from ten it stays down.</summary>
        void CountFrame(float dt)
        {
            _countTimer += dt;
            if (_countTimer >= RingRules.CountSeconds || Count == 0 && _countTimer >= 0f)
            {
                _countTimer = Count == 0 ? 0f : _countTimer - RingRules.CountSeconds;
                Count++;
                Emit(new FightEvent { Kind = FightEventKind.Count, Count = Count, Fighter = -1 });
            }
            if (Count == 0) return;
            float running = Count + _countTimer / RingRules.CountSeconds;
            foreach (var f in Fighters)
            {
                if (f.State != FighterState.Down) continue;
                if (Count >= 10)
                {
                    f.State = FighterState.KnockedOut;
                    Finish(FightEnd.KnockOut, 1 - f.Index);
                    Emit(new FightEvent { Kind = FightEventKind.KnockedOut, Fighter = f.Index });
                    return;
                }
                if (f.GetUpAt < RingRules.StaysDownFrom && running > f.GetUpAt)
                {
                    float less = 0.1f * Mathf.Min(4, f.Knockdowns);
                    f.State = FighterState.Boxing;
                    f.MaxHealth = 1f - less;
                    f.Health = f.MaxHealth;
                    f.LostInRound[Round - 1] += less;  // the judges count it as health lost too (Wii)
                    f.Stagger = 0f;
                    f.ResetGloves(false);
                    Emit(new FightEvent { Kind = FightEventKind.GotUp, Fighter = f.Index, Count = Count });
                }
            }
            if (!Fighters[0].Boxing || !Fighters[1].Boxing) return;
            Phase = FightPhase.Boxing;
            Count = 0;
        }

        void EndRound()
        {
            Emit(new FightEvent { Kind = FightEventKind.RoundEnd, Count = Round, Fighter = -1 });
            StopGloves();
            if (Round >= RingRules.Rounds)
            {
                Decide();
                return;
            }
            Phase = FightPhase.BetweenRounds;
            _restLeft = RingRules.BetweenRoundsSeconds;
        }

        void StartRound(int round)
        {
            Round = round;
            RoundClock = 0f;
            Phase = FightPhase.Boxing;
            foreach (var f in Fighters)
            {
                f.Health = Mathf.Min(1f, f.Health + RingRules.BetweenRoundsHealth);
                f.Stagger = 0f;
                f.ResetGloves(false);
            }
            Emit(new FightEvent { Kind = FightEventKind.RoundStart, Count = round, Fighter = -1 });
        }

        /// <summary>After the last round, the judges (Wii's): a round goes to whoever lost less health in it, by more than 0.1,
        /// else it's even; more rounds win, as many each is a draw. Between two people (ours) it's then whoever lost less over the whole
        /// bout: nobody wants to have boxed three rounds against a friend for nothing.</summary>
        void Decide()
        {
            int a = 0, b = 0;
            for (int r = 0; r < RingRules.Rounds; r++)
            {
                int w = RoundWinner(r);
                if (w == 0) a++;
                else if (w == 1) b++;
            }
            if (a == b && People)
            {
                float d = Lost(Fighters[0]) - Lost(Fighters[1]);
                if (Mathf.Abs(d) > 0.01f) { if (d < 0f) a++; else b++; }
            }
            if (a == b) Finish(FightEnd.Draw, -1);
            else Finish(FightEnd.Decision, a > b ? 0 : 1);
            Emit(new FightEvent { Kind = FightEventKind.Decision, Fighter = Winner });
        }

        static float Lost(Fighter f)
        {
            float all = 0f;
            foreach (float l in f.LostInRound) all += l;
            return all;
        }

        /// <summary>Who the judges give round <paramref name="round"/> (from 0) to; -1 = even.</summary>
        public int RoundWinner(int round)
        {
            float d = Fighters[0].LostInRound[round] - Fighters[1].LostInRound[round];
            return Mathf.Abs(d) <= RingRules.RoundMargin ? -1 : d < 0f ? 0 : 1;
        }

        void Finish(FightEnd end, int winner)
        {
            End = end;
            Winner = winner;
            Phase = FightPhase.Over;
        }

        void Emit(FightEvent e)
        {
            e.Time = Time;
            Events.Add(e);
            OnEvent?.Invoke(e);
        }

        static float Sq(float x) => x * x;

        static Vector3 Closest(Vector3 a, Vector3 b, Vector3 p)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return a + ab * t;
        }

        // ---- test hooks
        /// <summary>Puts a fighter's body and gloves at rest where its input says, at once (tests, the start of a round).</summary>
        public void Settle()
        {
            foreach (var f in Fighters)
            {
                f.Lean = Mathf.Clamp(f.Input.Lean, -RingRules.MaxLean, RingRules.MaxLean);
                f.Back = Mathf.Clamp(f.Input.Back, 0f, RingRules.MaxBack);
                f.ResetGloves();
            }
        }

        /// <summary>Ends the round now (tests).</summary>
        public void EndRoundNow() => RoundClock = RingRules.RoundSeconds;
    }
}
