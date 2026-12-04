using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>
    /// A shot from the camera (Koshi!): a hand (or both) going up quickly and ending above the shoulders, like a set shot.
    /// Each hand's height and place go through a median of its last three samples (a jump of one frame never gets
    /// through) and the rise must be quick two samples running (a glitch of two frames is a step up then one back: never
    /// two up in a row). Ready again once the shooting hand is back down at the shoulders (the next ball). The aim is
    /// where the hands went up: both hands from the shoulders' middle, one hand from its own shoulder (a one-handed shot
    /// straight up is straight), <see cref="AimSpan"/> torso lengths aside = the hoop's whole way to that side.
    /// </summary>
    public sealed class ShotDetector
    {
        /// <summary>Torso lengths a second upward, two samples running: a shot. Raising the arms slowly is ~1; a child's
        /// shot ~2.5-5.</summary>
        public const float RiseSpeed = 1.6f;
        /// <summary>The hand ends at least this far above the shoulders.</summary>
        public const float AboveShoulders = 0.15f;
        /// <summary>The next shot needs the hand back at (or below) the shoulders plus this.</summary>
        public const float RearmAt = 0.05f;
        public const float AimSpan = 0.75f;

        readonly Vector2[,] _raw = new Vector2[2, 3];
        readonly int[] _samples = new int[2], _quick = new int[2];
        readonly Vector2[] _at = new Vector2[2];
        bool _armed = true;
        int _shooter = -1;

        public int Shots { get; private set; }
        /// <summary>The last shot's aim, -1 (all the way left) .. 1.</summary>
        public float Aim { get; private set; }
        /// <summary>Where the aim is now (the hands where they are), for the marker on the backboard.</summary>
        public float AimNow { get; private set; }
        /// <summary>The hand that shot last (0 = the left).</summary>
        public int Hand { get; private set; }
        public bool Armed => _armed;

        public void Reset()
        {
            _samples[0] = _samples[1] = 0;
            _quick[0] = _quick[1] = 0;
            _armed = true;
        }

        static float Median(float a, float b, float c) => Mathf.Max(Mathf.Min(a, b), Mathf.Min(Mathf.Max(a, b), c));

        /// <summary>One sample of the body; true when a shot left the hands.</summary>
        public bool Update(StageBody body, float dt)
        {
            if (body == null || !body.Present || dt <= 0f)
            {
                _samples[0] = _samples[1] = 0;
                return false;
            }
            float shoulders = body.Shoulders.y;
            bool shot = false;
            for (int h = 0; h < 2; h++)
            {
                var part = h == 0 ? Part.LeftHand : Part.RightHand;
                if (!body.Sees(part))
                {
                    _samples[h] = 0;
                    _quick[h] = 0;
                    continue;
                }
                _raw[h, _samples[h] % 3] = body[part];
                _samples[h]++;
                if (_samples[h] < 3)
                {
                    _at[h] = body[part];
                    continue;
                }
                var at = new Vector2(Median(_raw[h, 0].x, _raw[h, 1].x, _raw[h, 2].x), Median(_raw[h, 0].y, _raw[h, 1].y, _raw[h, 2].y));
                float rise = (at.y - _at[h].y) / dt;
                _at[h] = at;
                _quick[h] = rise >= RiseSpeed ? _quick[h] + 1 : 0;
                if (_armed && _quick[h] >= 2 && at.y >= shoulders + AboveShoulders)
                {
                    shot = true;
                    _shooter = h;
                }
            }
            AimNow = AimOf(body, shoulders);
            if (shot)
            {
                _armed = false;
                Shots++;
                Hand = _shooter;
                Aim = AimNow;
            }
            else if (!_armed && _shooter >= 0 && (_samples[_shooter] == 0 || _at[_shooter].y <= shoulders + RearmAt)) _armed = true;
            return shot;
        }

        float AimOf(StageBody body, float shoulders)
        {
            bool l = _samples[0] >= 3 && _at[0].y >= shoulders - 0.2f, r = _samples[1] >= 3 && _at[1].y >= shoulders - 0.2f;
            float offset;
            if (l && r) offset = (_at[0].x + _at[1].x) * 0.5f - body.Shoulders.x;
            else if (l) offset = _at[0].x - body[Part.LeftShoulder].x;
            else if (r) offset = _at[1].x - body[Part.RightShoulder].x;
            else return AimNow;
            return Mathf.Clamp(offset / AimSpan, -1f, 1f);
        }
    }

    /// <summary>
    /// Koshi! (arcade basketball, replaced Topi!'s keep-ups on 2026-11-22: the user, "topi doesnt work correctly, it never
    /// falls, maybe replace with a better arcade game"): the fairground's basketball machine, the most played machine in
    /// family arcades. A ball is always in the hands; a quick set shot (<see cref="ShotDetector"/>) throws it at the hoop,
    /// aimed by where the hands went up; the next ball comes back down the ramp. Like the arcades' machines the minute
    /// has stages: the hoop stands still (every straight shot goes in), then slides side to side (aim at it, or wait for
    /// it), then the bonus: quicker, and a basket is worth more. Three baskets in a row and the ball catches fire: double
    /// points until a miss. A shot right at the hoop is a swish (a little more); a little off it rattles off the rim, in
    /// or out (half each, by the aim); further off is a miss.
    /// </summary>
    public sealed class HoopRules : MachineRules
    {
        public override Machine Booth => Machine.Hoops;

        /// <summary>Seconds from the hands to the rim.</summary>
        public const float Flight = 0.8f;
        /// <summary>Seconds before the next ball is in the hands.</summary>
        public const float Reload = 0.45f;
        /// <summary>How far off the hoop (aim units: -1 .. 1 across the machine) a shot is a swish, goes in, catches the
        /// rim.</summary>
        public const float Swish = 0.12f, Clean = 0.32f, RimReach = 0.5f;
        public const int BasketPoints = 20, BonusPoints = 30, SwishBonus = 5;
        /// <summary>The share of the minute when the hoop starts moving, and when the bonus starts.</summary>
        public const float MovingFrom = 0.33f, BonusFrom = 0.72f;
        public const int FireAfter = 3;

        public enum Outcome { Swish, Clean, RimIn, RimOut, Air }

        public sealed class Ball
        {
            public int Id;
            public float Thrown, Arrive, Aim;
            public int Hand;
            public bool Done;
            public Outcome Result;
            public bool OnFire;
        }

        public sealed class Board
        {
            public readonly ShotDetector Detector = new ShotDetector();
            public readonly List<Ball> Balls = new List<Ball>();
            public float ReadyAt;
            public int Streak, BestStreak, Baskets, Swishes, Shots, Misses;
            public bool Fire;
        }

        public readonly Board[] Boards;
        int _ids, _stage;

        public HoopRules(int players, float duration = 60f, int seed = 1) : base(players, duration)
        {
            Boards = new Board[Players];
            for (int p = 0; p < Players; p++) Boards[p] = new Board();
            _phase = (seed % 7) * 0.4f;
        }

        readonly float _phase;

        /// <summary>0 still, 1 sliding, 2 the bonus.</summary>
        public int StageNow => Progress >= BonusFrom ? 2 : Progress >= MovingFrom ? 1 : 0;
        public bool Bonus => StageNow == 2;

        /// <summary>Where the hoop is at <paramref name="time"/>, -1 .. 1 across the machine.</summary>
        public float HoopX(float time)
        {
            float start = MovingFrom * Duration, bonus = BonusFrom * Duration;
            if (time < start) return 0f;
            float since = time - start;
            const float Slow = 2f * Mathf.PI / 4.2f, Quick = 2f * Mathf.PI / 2.8f;
            // the phase runs on without a jump when the bonus quickens it; the slide eases in from still
            float phase = time < bonus ? since * Slow : (bonus - start) * Slow + (time - bonus) * Quick;
            float amp = time < bonus ? 0.55f * Mathf.Clamp01(since / 1.5f) : Mathf.Lerp(0.55f, 0.72f, Mathf.Clamp01((time - bonus) / 2f));
            return amp * Mathf.Sin(phase + _phase);
        }

        public float HoopNow => HoopX(Time);

        /// <summary>Tests and keys: a shot now, aimed at <paramref name="aim"/>.</summary>
        public void Shoot(int player, float aim, int hand = 1)
        {
            if (player < 0 || player >= Players) return;
            var b = Boards[player];
            if (Time < b.ReadyAt || Finished) return;
            Throw(player, b, Mathf.Clamp(aim, -1f, 1f), hand);
        }

        protected override void OnStep(float dt, StageBody[] bodies)
        {
            int stage = StageNow;
            if (stage != _stage)
            {
                _stage = stage;
                for (int p = 0; p < Players; p++) Emit(EventKind.Stage, p, Vector2.zero, variant: stage);
            }
            for (int p = 0; p < Players; p++)
            {
                var b = Boards[p];
                var body = BodyOf(bodies, p);
                if (b.Detector.Update(body, dt) && Time >= b.ReadyAt && Left > 0.3f) Throw(p, b, b.Detector.Aim, b.Detector.Hand);
                for (int i = b.Balls.Count - 1; i >= 0; i--)
                {
                    var ball = b.Balls[i];
                    if (!ball.Done && Time >= ball.Arrive) Land(p, b, ball);
                    if (ball.Done && Time > ball.Arrive + 1.4f) b.Balls.RemoveAt(i);
                }
            }
        }

        void Throw(int p, Board b, float aim, int hand)
        {
            var ball = new Ball { Id = ++_ids, Thrown = Time, Arrive = Time + Flight, Aim = aim, Hand = hand, OnFire = b.Fire };
            b.Balls.Add(ball);
            b.Shots++;
            b.ReadyAt = Time + Reload;
            Emit(EventKind.Shot, p, new Vector2(aim, 0f), item: ball.Id, hand: hand);
        }

        void Land(int p, Board b, Ball ball)
        {
            ball.Done = true;
            ball.Result = Predict(ball);
            bool made = ball.Result is Outcome.Swish or Outcome.Clean or Outcome.RimIn;
            var at = new Vector2(HoopX(ball.Arrive), 0f);
            if (!made)
            {
                b.Misses++;
                b.Streak = 0;
                bool wasFire = b.Fire;
                b.Fire = false;
                Emit(EventKind.Miss, p, at, item: ball.Id, variant: ball.Result == Outcome.RimOut ? 0 : 1,
                     direction: new Vector2(Mathf.Sign(ball.Aim - HoopX(ball.Arrive)), 0f));
                if (wasFire) Emit(EventKind.FireOut, p, at);
                return;
            }
            b.Baskets++;
            b.Streak++;
            b.BestStreak = Mathf.Max(b.BestStreak, b.Streak);
            int points = Bonus ? BonusPoints : BasketPoints;
            if (ball.Result == Outcome.Swish)
            {
                points += SwishBonus;
                b.Swishes++;
            }
            if (b.Fire) points *= 2;
            Add(p, points);
            Emit(EventKind.Basket, p, at, points, b.Streak, ball.Id, ball.Result == Outcome.Swish ? 0 : ball.Result == Outcome.Clean ? 1 : 2);
            if (!b.Fire && b.Streak >= FireAfter)
            {
                b.Fire = true;
                Emit(EventKind.Fire, p, at, combo: b.Streak);
            }
        }

        /// <summary>How a ball in the air will land (the hoop's slide is known ahead: the view flies it there).</summary>
        public Outcome Predict(Ball ball)
        {
            float off = Mathf.Abs(ball.Aim - HoopX(ball.Arrive));
            return off <= Swish ? Outcome.Swish : off <= Clean ? Outcome.Clean : off <= RimReach
                ? (Hash(ball.Id) < 0.5f ? Outcome.RimIn : Outcome.RimOut) : Outcome.Air;
        }

        static float Hash(int id)
        {
            uint x = (uint)id * 2654435761u;
            x ^= x >> 15;
            return (x & 0xFFFF) / 65535f;
        }
    }
}
