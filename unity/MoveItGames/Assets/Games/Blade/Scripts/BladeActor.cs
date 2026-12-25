using UnityEngine;

namespace MoveIt.Games.Blade
{
    /// <summary>
    /// How a duellist moves: from what the rules say it is doing (<see cref="Duellist"/>) to how its body stands
    /// (<see cref="FolkPose"/>). A person's sword is their hand every frame (<see cref="SwordPose"/>, Wii's MotionPlus sword), the
    /// body comes along; the computer's is played: a wind-up drawn back the other way and held (the tell), the cut with the whole
    /// body behind it, thrown back by a block, bent by a hit. Everything goes from where it is, on springs: nothing jumps.
    /// </summary>
    public sealed class BladeActor
    {
        public const float Shoulders = 0.885f;
        /// <summary>A person's hand (torso lengths about the shoulders) on the duellist: metres a torso length, how far before the
        /// chest and how much further by the arm's reach.</summary>
        const float HeldScale = 0.33f, HeldFront = 0.10f, HeldReach = 0.31f;
        /// <summary>A blocked person's sword is knocked back this long (s) before it's back in the hand.</summary>
        const float KnockSeconds = 0.35f;
        /// <summary>A person's strike, once it's known: the drawn sword goes on through along its way in this long (s), stays there a
        /// moment, and is given back to the hand (the camera's news of the hand is a tenth of a second old, a strike is hardly longer: a sword
        /// that only follows trails behind every one of them).</summary>
        const float WhipSeconds = 0.10f, WhipHolds = 0.06f, WhipBack = 0.17f;
        /// <summary>A sword knocked out of a hand is this long in the air (s).</summary>
        public const float FlySeconds = 0.95f;

        Vector3 _handR = new Vector3(0.20f, 0.74f, 0.26f), _handL = new Vector3(-0.21f, 0.66f, 0.14f), _blade = new Vector3(-0.1f, 0.7f, 0.6f), _edge = Vector3.down, _torso, _head;
        float _crouch, _stride;
        // the body thrown about: forward and aside (degrees), a spring each
        Vector2 _bend, _bendGo;
        float _hop, _hopGo;
        // the sword knocked out of the hand: from where, to where it sticks in the ground
        Vector3 _flyFrom, _flyTo;
        Quaternion _flyTurn = Quaternion.identity, _stick = Quaternion.identity;
        Vector3 _flyAxis = Vector3.right;
        float _breath;

        // a strike under way: how long, from where, which way
        float _whip = 9f, _whipFrom;
        Vector3 _whipBlade, _whipHand, _whipWay = Vector3.right;

        /// <summary>This person strikes, that way (their own view): the sword goes through now.</summary>
        public void Whip(Vector2 way)
        {
            if (_whip < 0.12f || way.sqrMagnitude < 1e-6f) return;
            _whip = 0f;
            _whipWay = V(way.x, way.y, 0f).normalized;
            _whipBlade = _blade;
            _whipHand = _left ? _handL : _handR;
            // from where the sword is already (further round than straight ahead: it still has a way to go)
            _whipFrom = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(_blade, _whipWay), Mathf.Max(0.05f, _blade.z)) * Mathf.Rad2Deg, -80f, 15f);
        }

        /// <summary>The camera saw more of it: its way is surer.</summary>
        public void WhipOn(Vector2 way) { if (_whip < WhipSeconds && way.sqrMagnitude > 1e-6f) _whipWay = V(way.x, way.y, 0f).normalized; }
        public bool Whipping => _whip < WhipSeconds + WhipHolds;
        bool _left;

        /// <summary>A hit: which way it throws the body (the duellist's own view: x its right, y toward its front), how hard (0..1).</summary>
        public void Struck(Vector2 way, float hard)
        {
            _bendGo += new Vector2(way.y, way.x) * (520f * (0.35f + hard));
            _hopGo += 0.9f + 1.7f * hard;
        }

        public void Jolt(float back) => _bendGo.x -= back * 420f;

        public void Reset()
        {
            _bend = _bendGo = Vector2.zero;
            _hop = _hopGo = 0f;
            _whip = 9f;
        }

        /// <summary>Its sword is knocked out of its hand, from here: it turns over in the air and sticks in the ground at
        /// <paramref name="to"/>.</summary>
        public void Loses(Vector3 from, Quaternion turn, Vector3 to)
        {
            _flyFrom = from;
            _flyTurn = turn;
            _flyTo = to + Vector3.up * 0.80f;
            var way = (to - from); way.y = 0f;
            way = way.sqrMagnitude > 0.01f ? way.normalized : Vector3.forward;
            _flyAxis = Vector3.Cross(Vector3.up, way);
            _stick = Quaternion.LookRotation((Vector3.down + way * 0.26f).normalized, way);
        }

        /// <summary>The sword in the air, this long after.</summary>
        void Fly(ref FolkPose p, float t)
        {
            float u = Mathf.Clamp01(t / FlySeconds);
            var at = Vector3.Lerp(_flyFrom, _flyTo, 1f - (1f - u) * (1f - u) * (0.35f + 0.65f * (1f - u))) + Vector3.up * (1.55f * 4f * u * (1f - u));
            var turning = Quaternion.AngleAxis((u - 1f) * 1080f, _flyAxis) * _stick;
            var turn = Quaternion.Slerp(Quaternion.AngleAxis(u * 900f, _flyAxis) * _flyTurn, turning, Mathf.SmoothStep(0f, 1f, u * 3f));
            float after = t - FlySeconds;
            if (after > 0f) turn = Quaternion.AngleAxis(11f * Mathf.Exp(-after * 5f) * Mathf.Sin(after * 46f), Vector3.right) * _stick;
            p.Loose = true;
            p.SwordAt = at;
            p.SwordTurn = turn;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        /// <summary>The camera stands beside the two (the walk-in, a sword lost): their blades turn their flat to it.</summary>
        public bool Aside;
        /// <summary>The edge's way for a blade held so that whoever looks on sees the flat of it, not a line.</summary>
        Vector3 Flat(Vector3 blade) => Aside ? (blade.y * blade.y + blade.z * blade.z > 0.02f ? V(0f, blade.z, -blade.y).normalized : Vector3.up)
            : blade.x * blade.x + blade.y * blade.y > 0.02f ? V(-blade.y, blade.x, 0f).normalized : Vector3.up;
        public static Vector3 World(Vector2 p) => new Vector3(p.x, 0f, p.y);

        /// <summary>Stands as <paramref name="d"/> does. <paramref name="held"/>: the person's own sword just now.</summary>
        public FolkPose Duel(Duellist d, SwordPose? held, float dt)
        {
            _breath += dt;
            _whip += dt;
            if (d.Stance == Stance.Recoil || d.Stance == Stance.Clash || d.Stance == Stance.Hurt || d.Stance == Stance.Disarmed) _whip = 9f;
            if (d.Stance == Stance.Disarmed) return Lost(d, dt);
            Vector3 handR, handL, blade, edge = Vector3.down, torso = Vector3.zero, head = Vector3.zero;
            float crouch = 0.035f + 0.010f * Mathf.Sin(_breath * 3.1f + d.Index), stride = 0.12f, quick = 16f;
            bool left = false;
            var way = new Vector3(d.Cut.Way.x, d.Cut.Way.y, 0f);
            switch (d.Stance)
            {
                case Stance.Guard:
                {
                    float a = d.GuardAngle * Mathf.Deg2Rad;
                    var across = V(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    if (across.x > 0.02f) across = -across;   // the hilt in the right hand
                    var middle = V(0f, Shoulders + 0.02f, 0.33f);
                    handR = middle - across * 0.40f;
                    handL = middle + across * 0.40f;
                    blade = across;
                    edge = V(-across.y, across.x, 0f);   // (its flat toward the other: that is what one sees of a guard)
                    torso = V(3f, 0f, 0f);
                    crouch += 0.03f;
                    quick = 22f;
                    break;
                }
                case Stance.Windup:
                {
                    // the tell: drawn back the other way from the cut it shows, held, the body coiled; it shakes a little at the end
                    way = V(d.Cut.ShownWay.x, d.Cut.ShownWay.y, 0f);
                    float t = d.Length > 0f ? Mathf.Clamp01(d.Clock / d.Length) : 1f, e = 1f - (1f - t) * (1f - t) * (1f - t);
                    float shake = t > 0.7f ? 0.010f * Mathf.Sin(_breath * 70f) : 0f;
                    handR = V(0.03f + shake, Shoulders + 0.12f, 0.12f) - way * (0.34f * e);
                    handR.z = 0.10f - 0.12f * e;
                    handL = V(-0.20f, 0.80f, 0.26f);
                    blade = (-way * 1.0f + Vector3.up * 0.42f + Vector3.back * 0.45f).normalized;
                    // (for a cut upward it hangs low beside them: straight below the hand their own body hid it)
                    float low = Mathf.Clamp01(way.y * 1.4f - 0.3f);
                    handR = Vector3.Lerp(handR, V(0.33f + shake, 0.60f, 0.10f), low * e);
                    blade = Vector3.Slerp(blade, V(0.72f, -0.52f, 0.10f).normalized, low);
                    edge = Flat(blade);
                    torso = V(-7f * e + 8f * way.y * e, -30f * way.x * e, -6f * way.x * e);
                    head = V(0f, 14f * way.x * e, 0f);
                    crouch += 0.05f * e;
                    stride = 0.20f;
                    quick = 15f;
                    break;
                }
                case Stance.Cutting:
                {
                    float t = Mathf.Clamp01(d.Clock / (d.LungeSeconds + 0.15f)), e = 1f - (1f - t) * (1f - t);
                    float th = Mathf.Lerp(-105f, 92f, e) * Mathf.Deg2Rad;
                    var forward = V(0f, 0.06f, 1f);
                    blade = forward * Mathf.Cos(th) + way * Mathf.Sin(th);
                    handR = V(0.02f, Shoulders - 0.02f, 0.18f + 0.26f * Mathf.Cos(th)) + way * (0.30f * Mathf.Sin(th));
                    handL = V(-0.26f, 0.72f, -0.06f);
                    edge = way;
                    torso = V(16f - 14f * way.y * e, 30f * way.x * Mathf.Sin(th), 8f * way.x * Mathf.Sin(th));
                    crouch += 0.075f;
                    stride = 0.42f;
                    quick = 48f;
                    break;
                }
                case Stance.Recoil:
                case Stance.Clash:
                {
                    // knocked back up over the shoulder (Wii's "attack mistake"), reeling
                    float side = d.Cut.Way.x >= 0f ? -1f : 1f;
                    float reel = Mathf.Sin(d.Clock * 11f) * Mathf.Exp(-d.Clock * 2.2f);
                    handR = V(0.22f, Shoulders + 0.30f, -0.02f) + V(0.05f * reel, 0f, 0f);
                    handL = V(-0.34f, 0.92f + 0.10f * reel, 0.06f);
                    blade = V(0.30f * side + 0.25f * reel, 0.85f, -0.65f);
                    torso = V(-17f + 7f * reel, 10f * reel, 9f * reel);
                    head = V(-8f, 0f, 6f * reel);
                    crouch += 0.02f;
                    stride = 0.24f;
                    quick = 26f;
                    break;
                }
                case Stance.Hurt:
                    handR = V(0.30f, 0.62f, 0.12f);
                    handL = V(-0.30f, 0.80f, 0.12f);
                    blade = V(0.55f, -0.35f, 0.65f);
                    quick = 20f;
                    stride = 0.26f;
                    break;
                default:
                {
                    // ready: the sword before it, breathing; a computer's leans as its stance does
                    float a = d.Input.SwordAngle * Mathf.Deg2Rad, sway = Mathf.Sin(_breath * 2.3f + d.Index * 2f);
                    handR = V(0.17f, 0.73f + 0.014f * sway, 0.27f);
                    handL = V(-0.21f, 0.68f - 0.010f * sway, 0.17f);
                    blade = V(Mathf.Cos(a) * 0.55f - 0.12f, 0.55f + 0.25f * Mathf.Sin(a), 0.62f);
                    // (yours a little out to the side: it isn't hidden behind your head)
                    if (d.Index == 0) { handR = V(0.25f, 0.78f + 0.014f * sway, 0.24f); blade.x += 0.34f; }
                    edge = Flat(blade);
                    torso = V(4f, -7f + 2f * sway, 0f);
                    quick = d.Stance == Stance.Returning ? 9f : 11f;
                    break;
                }
            }

            if (held.HasValue)
            {
                // the person's own sword: where their hand is, now (the reader has smoothed it on the camera's clock)
                var h = held.Value;
                left = h.Hand < 0 && !h.Guard;
                var hilt = Held(h.Hilt, h.Reach);
                var other = h.Guard ? Held(h.Other, h.Reach) : Held(h.Other, 0.15f);
                blade = h.Blade;
                bool mine = !(d.Stance == Stance.Recoil || d.Stance == Stance.Clash) || d.Clock >= KnockSeconds;
                float w = mine ? 0f : (1f - d.Clock / KnockSeconds) * (1f - d.Clock / KnockSeconds);
                if (h.Guard && h.Hilt.x < h.Other.x) { (hilt, other) = (other, hilt); blade = -blade; }   // (the hilt in the right hand)
                _left = left;
                if (_whip < WhipSeconds + WhipHolds + WhipBack)
                {
                    // through along the strike's way, then back to the hand
                    float t = Mathf.Clamp01(_whip / WhipSeconds), e = 1f - (1f - t) * (1f - t);
                    float th = Mathf.Lerp(_whipFrom, 86f, e) * Mathf.Deg2Rad, on = Mathf.Clamp01(_whip / 0.035f), own = Mathf.Clamp01((_whip - WhipSeconds - WhipHolds) / WhipBack);
                    own = own * own * (3f - 2f * own);
                    var through = V(0f, 0.05f, Mathf.Cos(th)) + _whipWay * Mathf.Sin(th);
                    var hand = V(left ? -0.03f : 0.03f, Shoulders - 0.02f, 0.20f + 0.24f * Mathf.Cos(th)) + _whipWay * (0.30f * Mathf.Sin(th));
                    blade = Vector3.Slerp(Vector3.Slerp(_whipBlade, through.normalized, on), h.Blade, own);
                    hilt = Vector3.Lerp(Vector3.Lerp(_whipHand, hand, on), hilt, own);
                }
                if (!h.Guard && h.Hand == 0) other = hilt - blade * 0.09f;                                 // both on the grip
                var knocked = V(0.22f, Shoulders + 0.30f, -0.02f);
                hilt = Vector3.Lerp(hilt, knocked, w);
                blade = Vector3.Slerp(blade, V(0.2f, 0.85f, -0.65f), w);
                if (left) { _handL = hilt; _handR = other; }
                else { _handR = hilt; _handL = other; }
                _blade = blade.normalized;
                _edge = d.Stance == Stance.Cutting ? way : Flat(_blade);
                // the body goes with the hand, a cut's lean on top
                torso = V(d.Stance == Stance.Cutting || Whipping ? 13f : 3f, Mathf.Clamp(hilt.x * (left ? 42f : 34f) - 6f, -24f, 24f), 0f);
                if (d.Stance == Stance.Recoil && !mine) torso.x = -14f;
            }
            else
            {
                float k = dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * quick);
                _handR = Vector3.Lerp(_handR, handR, k);
                _handL = Vector3.Lerp(_handL, handL, k);
                _blade = Vector3.Slerp(_blade, blade.normalized, k);
                _edge = Vector3.Slerp(_edge, edge, k);
            }
            Ease(torso, head, crouch, stride, dt, d.Stance == Stance.Cutting || held.HasValue && Whipping ? 30f : 12f);

            var p = FolkPose.Standing(World(d.Position) + Vector3.up * _hop, Mathf.Atan2(d.Facing.x, d.Facing.y) * Mathf.Rad2Deg);
            p.HandR = _handR; p.HandL = _handL; p.Blade = _blade; p.Edge = _edge;
            Body(ref p);
            p.Left = left;
            // at its tree it looks round for it, the body drawn in
            if (d.Cornered && d.Free && !held.HasValue)
            {
                float look = Mathf.Clamp01(Mathf.Sin(_breath * 2.6f) * 3f - 1.6f);
                p.Head.y += 62f * look;
                p.Torso.x -= 5f;
                p.Crouch += 0.02f;
            }
            return p;
        }

        static Vector3 Held(Vector2 hand, float reach) => V(hand.x * HeldScale, Shoulders + hand.y * HeldScale, HeldFront + HeldReach * reach);

        void Ease(Vector3 torso, Vector3 head, float crouch, float stride, float dt, float quick)
        {
            float k = dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * quick);
            _torso = Vector3.Lerp(_torso, torso, k);
            _head = Vector3.Lerp(_head, head, k);
            _crouch = Mathf.Lerp(_crouch, crouch, k);
            _stride = Mathf.Lerp(_stride, stride, k);
            // the springs, in small steps
            for (float left = Mathf.Min(dt, 0.1f); left > 0f; left -= 0.008f)
            {
                float s = Mathf.Min(left, 0.008f);
                _bendGo += (-_bend * 210f - _bendGo * 15f) * s;
                _bend += _bendGo * s;
                _hopGo -= 11f * s;
                _hop += _hopGo * s;
                if (_hop <= 0f) { _hop = 0f; _hopGo = Mathf.Max(0f, _hopGo); }
            }
            _bend = new Vector2(Mathf.Clamp(_bend.x, -48f, 48f), Mathf.Clamp(_bend.y, -48f, 48f));
        }

        void Body(ref FolkPose p)
        {
            p.Torso = _torso + V(_bend.x, 0f, _bend.y);
            p.Head = _head + V(_bend.x * 0.55f - _torso.x * 0.5f, -_torso.y * 0.7f, _bend.y * 0.55f);
            p.Crouch = _crouch + Mathf.Abs(_bend.x) * 0.0012f;
            p.Stride = _stride;
        }

        /// <summary>Without its sword: thrown back, the arms up, then down on its seat (before its tree it leans against it).</summary>
        FolkPose Lost(Duellist d, float dt)
        {
            float t = d.Clock, down = Mathf.SmoothStep(0f, 1f, (t - 0.42f) / 0.42f), sway = Mathf.Sin(_breath * 2.1f);
            var at = World(d.Position) - World(d.Facing) * ((d.Cornered ? 0.10f : 0.22f) * Mathf.SmoothStep(0f, 1f, t / 0.5f));
            var p = FolkPose.Standing(at + Vector3.up * _hop, Mathf.Atan2(d.Facing.x, d.Facing.y) * Mathf.Rad2Deg);
            float fling = 0.07f * Mathf.Sin(t * 19f) * Mathf.Exp(-t * 2.5f);
            var handR = Vector3.Lerp(V(0.37f, 1.00f + fling, 0.02f), V(0.30f, 0.10f, -0.06f), down);
            var handL = Vector3.Lerp(V(-0.36f, 0.94f - fling, 0.05f), V(-0.30f, 0.10f, -0.08f), down);
            // sat there a while: a hand to the head
            float rub = Mathf.SmoothStep(0f, 1f, (t - 1.35f) / 0.4f);
            handR = Vector3.Lerp(handR, V(0.13f + 0.02f * Mathf.Sin(t * 13f), 0.86f, -0.02f), rub);
            float k = dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * 20f);
            _handR = Vector3.Lerp(_handR, handR, k);
            _handL = Vector3.Lerp(_handL, handL, k);
            _blade = V(0f, 0.3f, 1f);
            Ease(V(Mathf.Lerp(-16f, -9f, down), 0f, 0f), V(Mathf.Lerp(-8f, 12f, down), 6f * sway * down, -8f * rub), Mathf.Lerp(0.03f, 0.395f, down), 0.2f * (1f - down), dt, 15f);
            p.HandR = _handR; p.HandL = _handL; p.Blade = _blade;
            Body(ref p);
            p.Sit = down;
            Fly(ref p, t);
            return p;
        }

        // ---- outside the duel

        /// <summary>It holds itself like this, from however it stood.</summary>
        FolkPose Ease(FolkPose to, float dt, float quick)
        {
            float k = dt <= 0f ? 1f : 1f - Mathf.Exp(-dt * quick);
            to.HandR = _handR = Vector3.Lerp(_handR, to.HandR, k);
            to.HandL = _handL = Vector3.Lerp(_handL, to.HandL, k);
            to.Blade = _blade = Vector3.Slerp(_blade, to.Blade.normalized, k);
            to.Edge = _edge = Vector3.Slerp(_edge, Flat(_blade), k);
            Ease(to.Torso, to.Head, to.Crouch, to.Stride, dt, quick);
            Body(ref to);
            to.At.y += _hop;
            return to;
        }

        /// <summary>Walking (the round's start), the sword at its side.</summary>
        public FolkPose Walk(Vector3 at, float yaw, float dt)
        {
            _breath += dt;
            float s = Mathf.Sin(_breath * 9.5f);
            var p = FolkPose.Standing(at, yaw);
            p.HandR = V(0.23f, 0.62f, 0.12f + 0.12f * s);
            p.HandL = V(-0.23f, 0.62f, 0.10f - 0.14f * s);
            p.Blade = V(0.12f, -0.30f, 0.9f);
            p.Torso = V(4f, 5f * s, 0f);
            p.Crouch = 0.012f + 0.010f * Mathf.Abs(s);
            return Ease(p, dt, 14f);
        }

        /// <summary>Waiting before a bout: the sword up, looking at the other.</summary>
        public FolkPose Proud(Vector3 at, float yaw, float dt)
        {
            _breath += dt;
            float s = Mathf.Sin(_breath * 2.2f);
            var p = FolkPose.Standing(at, yaw);
            p.HandR = V(0.20f, 0.82f + 0.012f * s, 0.24f);
            p.HandL = V(-0.17f, 0.60f, 0.06f);
            p.Blade = V(-0.18f, 0.94f, 0.16f);
            p.Torso = V(-3f, -10f, 0f);
            p.Head = V(-2f, 4f, 0f);
            p.Crouch = 0.004f * s;
            p.Stride = 0.10f;
            return Ease(p, dt, 9f);
        }

        /// <summary>Winning: the sword thrown up again and again, a hop with it.</summary>
        public FolkPose Cheer(Vector3 at, float yaw, float dt, float since)
        {
            _breath += dt;
            float beat = Mathf.Repeat(since, 0.86f) / 0.86f, up = Mathf.Sin(Mathf.Clamp01(beat * 1.6f) * Mathf.PI);
            if (beat < 0.10f && _hop <= 0.001f && _hopGo <= 0.01f) _hopGo = 1.75f;
            var p = FolkPose.Standing(at, yaw);
            p.HandR = V(0.27f, 1.04f + 0.20f * up, 0.10f);
            p.HandL = V(-0.27f, 0.98f + 0.20f * up, 0.14f);
            p.Blade = V(0.10f + 0.12f * Mathf.Sin(_breath * 7f), 0.97f, 0.06f);
            p.Torso = V(-7f, 5f * Mathf.Sin(since * 3.6f), 0f);
            p.Head = V(-9f, 0f, 5f * Mathf.Sin(since * 3.6f));
            p.Crouch = 0.05f * (1f - up);
            return Ease(p, dt, 15f);
        }

        /// <summary>Losing: shoulders down, the sword's tip on the floor.</summary>
        public FolkPose Sad(Vector3 at, float yaw, float dt)
        {
            _breath += dt;
            float s = Mathf.Sin(_breath * 1.7f);
            var p = FolkPose.Standing(at, yaw);
            p.HandR = V(0.19f, 0.58f, 0.16f);
            p.HandL = V(-0.17f, 0.56f, 0.12f);
            p.Blade = V(0.15f, -0.62f, 0.75f);
            p.Torso = V(17f + 1.5f * s, 0f, 0f);
            p.Head = V(17f, 5f * s, 0f);
            p.Crouch = 0.03f;
            return Ease(p, dt, 5f);
        }

        /// <summary>Any pose at all, reached softly (the cutting, the judge).</summary>
        public FolkPose To(FolkPose p, float dt, float quick) { _breath += dt; return Ease(p, dt, quick); }
    }
}
