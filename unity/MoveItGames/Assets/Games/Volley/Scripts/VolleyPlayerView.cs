using UnityEngine;

namespace MoveIt.Games.Volley
{
    /// <summary>
    /// One of the four as they play: their <see cref="VolleyFigure"/> posed every frame from the rules' <see cref="VolleyPlayer"/>. Everything is made round the ball: whoever
    /// plays it is there with their feet and has their arms at it at the very moment (<see cref="Contact"/>), whatever they did before. The forearms make a plank for a dig, the
    /// fingers push a set, an attack is a run-up, a jump with the body drawn like a bow and a swing through the ball; blocks, dives with sand in the face, and between points joy
    /// (never the same twice in a row) or none. The player's own arms move the arms of whoever they play (<see cref="VolleyArms"/>).
    /// </summary>
    public sealed class VolleyPlayerView
    {
        /// <summary>Half an attack's time in the air (s); half a block's.</summary>
        const float JumpHalf = 0.38f, BlockHalf = 0.30f;
        /// <summary>A ball at this height is struck standing with an arm straight up.</summary>
        const float Reach = 1.46f;

        public readonly VolleyFigure Figure;
        VolleyPlayer _player;
        int _lastTouches = -1;
        Touch _touch = Touch.None;
        float _since = 10f;             // real seconds since its last touch: a held moment doesn't hold the arm
        Vector3 _ballAt;                // where that was, as drawn
        bool _rightHand = true;
        float _jump, _moodFor, _glad, _strain, _mine;
        double _apex = -10, _touchTime = -10;
        int _moods;
        PlayerPose _pose;
        bool _posed;
        Vector3 _nudge, _last, _run;
        float _back;                    // how fast it runs back to its place for the next point
        float _yaw;

        /// <summary>Under its feet, as drawn (y: how far off the sand).</summary>
        public Vector3 Feet { get; private set; }
        public float JumpHeight { get; private set; }
        /// <summary>Just now it left the sand, came down on it, dived along it (for the sand and the sounds).</summary>
        public bool TookOff { get; private set; }
        public bool Landed { get; private set; }
        public bool Slid { get; private set; }
        /// <summary>Two hands met in the air this frame, and where.</summary>
        public Vector3? Clapped { get; private set; }
        public bool Low { get => Figure.Low; set => Figure.Low = value; }

        public VolleyPlayerView(VolleyKit kit, PlayerLook who, Transform parent) { Figure = new VolleyFigure(kit, who, parent); }
        public void Destroy() => Figure.Destroy();

        /// <summary>What the player has to do with it this frame.</summary>
        public struct Around
        {
            /// <summary>The ball as drawn; the server holds it.</summary>
            public Vector3 Ball;
            public bool Rally;
            /// <summary>The one who plays it moves its arms (null: nobody, or not now).</summary>
            public VolleyArms Arms;
            public VolleyPlayerView Mate;
            /// <summary>It is over for good: the winners go on being glad.</summary>
            public bool Won;
            /// <summary>The camera is behind it: glad, it turns round.</summary>
            public bool Behind;
            /// <summary>For a picture it stands here (as drawn), not at its place in the match.</summary>
            public Vector3? Stands;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        /// <summary>It's elsewhere at once (the picture cuts).</summary>
        public void Cut() { _player = null; }
        /// <summary>Where it holds the ball before a serve.</summary>
        public Vector3 Holds => _last + Quaternion.Euler(0f, _yaw, 0f) * Held;
        static readonly Vector3 Held = new Vector3(0.02f, 0.84f, 0.27f);

        public void Flash(float much) => Figure.Flash(much);

        public void Animate(VolleyPlayer p, double now, float dt, in Around a)
        {
            _since += dt;
            _glad -= dt;
            _strain -= dt;
            Clapped = null;
            float face = p.Team == 0 ? 0f : 180f;
            var stand = a.Stands ?? VolleyStage.At(p.Position);
            if (p != _player)
            {
                // a new match: its clock starts again
                _player = p;
                _lastTouches = p.Touches;
                _apex = _touchTime = -10;
                _touch = Touch.None;
                _since = 10f;
                _nudge = Vector3.zero;
                _back = 0f;
                _yaw = face;
                _posed = false;
                _last = stand;
            }
            var jump = _last - stand;
            if ((jump - _nudge).sqrMagnitude > 0.8f * 0.8f && dt > 0f)
            {
                // everybody to their places for the next point: they run there
                _nudge = V(jump.x, 0f, jump.z);
                _back = Mathf.Clamp(_nudge.magnitude / 0.80f, 3.2f, 8.5f);
                _since = 10f;
            }
            if (p.Touches != _lastTouches) Touched(p, now);

            var toOwn = Quaternion.Inverse(Quaternion.Euler(0f, face, 0f));
            float until = (float)(p.ExpectTime - now);
            bool tip = p.Attack == Attack.Tip && now >= p.TellAt;
            if (p.Expect == Move.Hit && !p.Serving)
            {
                _apex = p.ExpectTime;
                if (now < _apex - JumpHalf) _jump = Mathf.Clamp(p.ExpectPoint.y - Reach + 0.03f, 0.20f, 1.10f) * (tip ? 0.55f : 1f);
            }

            // ---- where the feet go: under the ball when it comes, on their own way otherwise
            Vector3 want = Vector3.zero;
            float hurry = 5f;
            bool dives = p.DiveAt > 0 && now > p.DiveAt - 0.42 && now < p.DiveAt + 1.05;
            if (p.Expect != Move.None && !p.Serving && until < 0.55f && !dives)
            {
                var c = Contact(p.Expect == Move.Hit ? Touch.Spike : p.Expect == Move.Set ? Touch.Set : Touch.Bump, p.Controller >= 0 ? _rightHand : true);
                want = (VolleyStage.At(p.ExpectPoint) - Quaternion.Euler(0f, face, 0f) * c - stand) * Smooth(0.55f, 0.08f, until);
                want.y = 0f;
                hurry = 14f;
            }
            else if (_since < 0.32f && _touch is not (Touch.None or Touch.Shank) && !dives)
            {
                want = _ballAt - Quaternion.Euler(0f, face, 0f) * Contact(_touch, _rightHand) - stand;
                want.y = 0f;
                hurry = 30f;
            }

            // ---- glad or not
            float yaw = face;
            bool fives = false;
            if (p.Mood != 0)
            {
                if (_moodFor <= 0f) _moods++;
                _moodFor += dt;
                if (p.Mood > 0 && !a.Won && (_moods + p.Team) % 2 == 0 && a.Mate != null && _moodFor > 0.30f)
                {
                    // to each other, and a high five
                    var other = a.Mate._last - a.Mate._nudge;
                    var mid = (stand + other) * 0.5f;
                    var dir = other - stand;
                    dir.y = 0f;
                    if (dir.magnitude is > 0.5f and < 4.6f)
                    {
                        fives = true;
                        if (_moodFor < 2.1f) want = mid - dir.normalized * (_metFor > 0.7f ? 0.70f : 0.40f) - stand;     // (and a step back again)
                        hurry = 4.2f;
                        yaw = Quaternion.LookRotation(dir).eulerAngles.y;
                    }
                }
                if (p.Mood > 0 && a.Behind && !fives && _moodFor > 0.15f + 0.12f * (p.Index % 2)) yaw = face + 180f + (p.Index % 2 == 0 ? 24f : -24f);
            }
            else _moodFor = 0f;

            want = Vector3.ClampMagnitude(want, fives ? 2.4f : 0.95f);
            if (_back > 0f)
            {
                _nudge = Vector3.MoveTowards(_nudge, Vector3.zero, _back * dt);
                float left = _nudge.magnitude;
                if (left > 0.9f) yaw = Quaternion.LookRotation(-_nudge).eulerAngles.y;
                if (left < 0.02f || p.Expect != Move.None && !p.Serving && until < 0.4f) _back = 0f;
            }
            else _nudge = fives || p.Mood != 0 ? Vector3.MoveTowards(_nudge, want, dt * 3.1f) : Vector3.Lerp(_nudge, want, 1f - Mathf.Exp(-hurry * dt));
            var feet = stand + _nudge;
            var go = dt > 0f ? (feet - _last) / dt : Vector3.zero;
            _last = feet;
            if (go.sqrMagnitude > 144f) go = Vector3.zero;
            _run = Vector3.Lerp(_run, go, 1f - Mathf.Exp(-18f * dt));
            _yaw = Mathf.MoveTowardsAngle(_yaw, yaw, dt * 540f);
            var own = Quaternion.Inverse(Quaternion.Euler(0f, _yaw, 0f)) * _run;
            Vector3 Own(Vector3 world) => toOwn * (world - feet);

            // ---- the pose
            float sharp = 15f;
            float t = Time.time + p.Index * 1.7f;
            var q = a.Rally ? Ready(t) : Easy(t);
            // leaning into the run
            q.Torso.x += Mathf.Clamp(own.z * 3.2f, -10f, 17f);
            q.Torso.z += Mathf.Clamp(own.x * 2.6f, -13f, 13f);
            if (new Vector2(own.x, own.z).magnitude > 1.4f)
            {
                q.Crouch = Mathf.Min(q.Crouch, 0.05f);
                q.HandL = V(-0.17f, 0.72f, 0.16f); q.HandR = V(0.17f, 0.72f, 0.16f);
                q.FingerL = V(0.3f, 0.35f, 1f); q.FingerR = V(-0.3f, 0.35f, 1f);
            }

            if (p.Serving && p.Expect != Move.Hit)
            {
                // the ball on the left hand, the other one on it
                var b = Held;
                q = Easy(t);
                q.Crouch = 0.02f;
                q.HandL = b + V(-0.05f, -0.15f, -0.03f); q.PalmL = V(0.2f, 1f, 0.2f); q.FingerL = V(0.3f, 0.05f, 1f); q.ElbowL = V(-0.5f, -1f, -0.3f);
                q.HandR = b + V(0.17f, 0.05f, -0.09f); q.PalmR = V(-1f, -0.2f, 0.1f); q.FingerR = V(-0.35f, 0f, 1f);
                q.Stride = 0.10f;
            }
            else if (p.Expect == Move.Bump) { float k = Smooth(0.75f, 0.15f, until); q = PlayerPose.Lerp(q, Dig(0f), k); }
            else if (p.Expect == Move.Set) { float k = Smooth(0.80f, 0.25f, until); q = PlayerPose.Lerp(q, Setting(0f, Own(VolleyStage.At(p.ExpectPoint))), k); }
            else if (p.Expect == Move.Hit && p.Serving)
            {
                // it's up: the left hand after it, the right one back
                var b = Own(a.Ball);
                q = Cocked(b, _rightHand, 0.7f);
                q.Crouch = 0.05f;
                q.Stride = 0.16f;
                sharp = 11f;
            }

            // the player's own arms, until the ball is there
            float mine = a.Arms != null && _since > 0.34f && !dives && p.Mood == 0 && !(p.Serving && p.Expect != Move.Hit) ? a.Arms.Sure : 0f;
            mine = _mine = Mathf.MoveTowards(_mine, mine, dt * 7f);
            if (mine > 0f && a.Arms != null)
            {
                var m = q;
                m.HandL = a.Arms.L; m.HandR = a.Arms.R;
                Hands(ref m);
                float low = Smooth(0.72f, 0.55f, Mathf.Max(m.HandL.y, m.HandR.y)) * Smooth(0.34f, 0.18f, m.HandR.x - m.HandL.x);
                if (low > 0f) m = PlayerPose.Lerp(m, Dig(0f), low * 0.75f);
                q = PlayerPose.Lerp(q, m, mine);
                sharp = 26f;
            }

            // ---- up in the air
            float air = 0f;
            bool block = p.BlockAt >= 0 && now < p.BlockAt + BlockHalf + 0.3;
            double apex = block ? p.BlockAt : _apex;
            float half = block ? BlockHalf : JumpHalf, high = block ? 0.56f : _jump, off = (float)(now - (apex - half));
            bool flies = !dives && off > -0.20f && off < 2f * half + 0.22f;
            if (block && off <= -0.20f) { q = PlayerPose.Lerp(q, Wall(0f, 0.10f), 0.9f); }
            if (flies)
            {
                if (off < 0f)
                {
                    // down before it goes up, the arms thrown back
                    float c = Smooth(-0.20f, -0.03f, off);
                    var down = block ? Wall(0f, 0.20f) : Gather();
                    q = PlayerPose.Lerp(q, down, c);
                    sharp = 24f;
                }
                else if (off <= 2f * half)
                {
                    float u = off / half - 1f;      // -1 off the sand, 0 the top, 1 down again
                    air = high * (1f - u * u);
                    if (block) q = Wall(_touch == Touch.Block ? Smooth(0f, 0.10f, _since) : 0f, 0f);
                    else if (_touchTime < _apex - JumpHalf - 0.05)
                    {
                        bool right = p.Controller >= 0 ? _rightHand : true;
                        var b = Own(p.Expect == Move.Hit ? VolleyStage.At(p.ExpectPoint) : a.Ball);
                        b.y -= air;
                        q = tip ? Tipping(b) : Cocked(b, right, 1f);
                        sharp = 20f;
                    }
                    else { var free = Ready(t); free.Crouch = 0f; q = free; }
                    q.Air = true;
                    // the legs bend back as the body draws, and come down ahead
                    float bow = block ? 0.25f : 1f - Smooth(-0.1f, 0.7f, u);
                    q.FootL = Vector3.Lerp(V(-0.035f, -0.47f, 0.05f), V(-0.03f, -0.36f, -0.24f), bow);
                    q.FootR = Vector3.Lerp(V(0.035f, -0.47f, 0.02f), V(0.03f, -0.42f, -0.14f), bow);
                    q.Crouch = 0f;
                }
                else
                {
                    float l = 1f - (off - 2f * half) / 0.22f;
                    q.Crouch = Mathf.Max(q.Crouch, 0.20f * Mathf.Sin(l * Mathf.PI * 0.85f));
                    q.Torso.x += 14f * l;
                    sharp = 26f;
                }
            }

            // ---- the touch itself
            if (_since < 0.55f && _touch != Touch.None && !dives)
            {
                var b = Own(_ballAt);
                b.y -= air;
                float s = _since;
                switch (_touch)
                {
                    case Touch.Bump: q = PlayerPose.Lerp(Dig(Smooth(0f, 0.16f, s)), q, Smooth(0.26f, 0.55f, s)); sharp = 45f; break;
                    case Touch.Set: q = PlayerPose.Lerp(Setting(Smooth(0f, 0.12f, s), b), q, Smooth(0.28f, 0.55f, s)); sharp = 45f; break;
                    case Touch.Serve:
                    case Touch.Spike:
                    case Touch.Push:
                    {
                        bool air_ = q.Air;
                        Vector3 fl = q.FootL, fr = q.FootR;
                        var swing = Swing(b, _rightHand, s, _touch == Touch.Push ? 0.35f : _touch == Touch.Serve ? 0.75f : 1f);
                        q = PlayerPose.Lerp(swing, q, Smooth(0.30f, 0.55f, s));
                        q.Air = air_; q.FootL = fl; q.FootR = fr;
                        sharp = s < 0.06f ? 90f : 34f;
                        break;
                    }
                    case Touch.Shank:
                        q = PlayerPose.Lerp(Thrown(Smooth(0f, 0.18f, s)), q, Smooth(0.32f, 0.55f, s));
                        sharp = 40f;
                        break;
                }
            }

            // ---- along the sand
            bool slid = false;
            if (dives)
            {
                float k = (float)(now - (p.DiveAt - 0.42));
                float down = Smooth(0.05f, 0.40f, k) * (1f - Smooth(0.85f, 1.42f, k));
                var to = Own(p.Touches > 0 && _since < 1f ? _ballAt : a.Ball);
                to.y = 0f;
                if (to.sqrMagnitude < 0.02f) to = Vector3.forward;
                to = Vector3.RotateTowards(Vector3.forward, to.normalized, 1.35f, 0f);
                var flat = Stretched(to);
                q = PlayerPose.Lerp(q, flat, down);
                q.Tip = Quaternion.Slerp(Quaternion.identity, flat.Tip, down);
                air = 0.10f * Mathf.Sin(Mathf.Clamp01(k / 0.42f) * Mathf.PI);
                slid = k > 0.40f && k - dt <= 0.40f;
                sharp = 30f;
                if (k < 0.9f) _strain = 0.1f;
            }

            // ---- between points
            if (p.Mood > 0)
            {
                float m = _moodFor;
                if (fives)
                {
                    bool there = (feet - (a.Mate != null ? a.Mate._last : feet)).magnitude < 1.05f;
                    if (there && _moodFor > 0.5f)
                    {
                        if (_metFor <= 0f) _metFor = 0.0001f;
                        _metFor += dt;
                        float s = _metFor;
                        q = Easy(t);
                        float up = Smooth(0f, 0.16f, s), hit = Smooth(0.16f, 0.24f, s);
                        q.HandR = Vector3.Slerp(q.HandR, Vector3.Lerp(V(0.24f, 1.28f, -0.02f), V(0.02f, 1.24f, 0.33f), hit), up * (1f - Smooth(0.55f, 0.8f, s)));
                        q.FingerR = V(0f, 1f, 0.1f); q.PalmR = V(0f, 0f, 1f);
                        q.Crouch = 0.03f;
                        air = 0.10f * Mathf.Max(0f, Mathf.Sin((s - 0.08f) / 0.32f * Mathf.PI)) * (s is > 0.08f and < 0.40f ? 1f : 0f);
                        if (s >= 0.24f && s - dt < 0.24f && p.Index % 2 == 0) Clapped = Figure.PalmAt(1);
                        if (s > 0.8f) q = Joy(m, 1, t, out air);
                        sharp = 26f;
                    }
                    else if (_moodFor > 1.6f) q = Joy(m, 0, t, out air);
                }
                else q = Joy(m, a.Won ? p.Index % 3 : (_moods + p.Index) % 3, t, out air);
                if (!fives) sharp = 18f;
            }
            else
            {
                _metFor = 0f;
                if (p.Mood < 0) { q = Sorry((_moods + p.Index) % 3, _moodFor, t); sharp = 7f; }
            }

            // ---- where they look: the ball; each other when it's over
            var lookAt = fives && a.Mate != null ? a.Mate.Figure.HeadAt : p.Serving && p.Expect != Move.Hit ? feet + V(0f, 1.1f, p.Team == 0 ? 6f : -6f) : a.Ball;
            var look = Quaternion.Inverse(Quaternion.Euler(0f, _yaw, 0f)) * (lookAt - (feet + Vector3.up * (1.2f + air - q.Crouch)));
            if (p.Mood >= 0 && look.sqrMagnitude > 0.04f && !dives)
            {
                float side = Mathf.Clamp(Mathf.Atan2(look.x, Mathf.Max(0.05f, look.z)) * Mathf.Rad2Deg, -65f, 65f), up = Mathf.Clamp(Mathf.Atan2(look.y, new Vector2(look.x, look.z).magnitude) * Mathf.Rad2Deg, -42f, 58f);
                q.Head = V(-up - q.Torso.x * 0.3f, side, 0f);
            }

            // ---- shown
            if (_posed)
            {
                float k = 1f - Mathf.Exp(-sharp * dt);
                var head = Vector3.Lerp(_pose.Head, q.Head, 1f - Mathf.Exp(-13f * dt));
                bool hangs = q.Air;
                q = PlayerPose.Lerp(_pose, q, k);
                q.Air = hangs;
                q.Head = head;
            }
            _posed = true;
            _pose = q;
            q.At = feet + Vector3.up * air;
            q.Yaw = _yaw;
            q.Run = own;
            Figure.Set(q, dt);
            Figure.Feel(p.Mood > 0 || _glad > 0f ? Look.Glad : p.Mood < 0 ? Look.Sorry : _strain > 0f || flies && _touch != Touch.Spike && off > 0f && off < half ? Look.Strain : Look.Look);

            bool up_ = air > 0.04f && !dives;
            TookOff = up_ && JumpHeight <= 0.04f;
            Landed = !up_ && JumpHeight > 0.04f && !dives;
            Slid = slid;
            JumpHeight = dives ? 0f : air;
            Feet = q.At;
        }
        float _metFor;

        void Touched(VolleyPlayer p, double now)
        {
            _lastTouches = p.Touches;
            _touch = p.TouchKind;
            _touchTime = p.TouchTime;
            _ballAt = VolleyStage.At(p.TouchPoint);
            _rightHand = p.Controller < 0 || p.TouchRight;
            _since = 0f;
            if (_touch is Touch.Spike or Touch.Serve) _strain = 0.16f;
            if (_touch is Touch.Spike or Touch.Block) _glad = 0.7f;
            if (_touch == Touch.Serve || _touch is Touch.Spike or Touch.Push && Mathf.Abs((float)(now - _apex)) > JumpHalf)
            {
                // a hit with no jump under way: a hop with it, as high as it needs
                _apex = now + 0.05;
                _jump = Mathf.Clamp(p.TouchPoint.y - Reach + 0.03f, 0.10f, 0.55f);
            }
        }

        // ---- the poses, their own frame: x their right, y up from under the feet, z at the net

        /// <summary>Where the ball is as they play it so.</summary>
        static Vector3 Contact(Touch touch, bool right) => touch switch
        {
            Touch.Bump => V(0f, 0f, 0.42f),
            Touch.Set => V(0f, 0f, 0.07f),
            Touch.Serve => V(right ? 0.15f : -0.15f, 0f, 0.24f),
            Touch.Spike or Touch.Push => V(right ? 0.14f : -0.14f, 0f, 0.25f),
            Touch.Block => V(0f, 0f, 0.22f),
            _ => V(0f, 0f, 0.3f),
        };

        /// <summary>Hands on their way: palms and fingers as a hand at that height has them.</summary>
        static void Hands(ref PlayerPose p)
        {
            for (int s = -1; s <= 1; s += 2)
            {
                float y = s < 0 ? p.HandL.y : p.HandR.y, up = Smooth(0.72f, 1.15f, y);
                var finger = Vector3.Slerp(V(-s * 0.15f, -0.55f, 1f), V(-s * 0.12f, 1f, 0.15f), up);
                var palm = Vector3.Slerp(V(-s, 0.1f, 0f), V(-s * 0.35f, 0.35f, 1f), up);
                var elbow = Vector3.Slerp(V(s * 0.6f, -0.5f, -0.8f), V(s, -0.35f, 0.05f), up);
                if (s < 0) { p.FingerL = finger; p.PalmL = palm; p.ElbowL = elbow; } else { p.FingerR = finger; p.PalmR = palm; p.ElbowR = elbow; }
            }
        }

        /// <summary>The ball is in play: low, on the front of the feet, the hands open before the body.</summary>
        static PlayerPose Ready(float t)
        {
            var p = PlayerPose.Standing(default, 0f);
            float b = Mathf.Sin(t * 5.2f), c = Mathf.Sin(t * 2.6f);
            p.Crouch = 0.115f + 0.012f * b;
            p.Torso = V(20f + 1.2f * b, 2f * c, 1.5f * c);
            p.HandL = V(-0.21f, 0.565f, 0.29f + 0.008f * c); p.HandR = V(0.21f, 0.565f, 0.29f - 0.008f * c);
            p.PalmL = V(1f, 0.5f, 0f); p.PalmR = V(-1f, 0.5f, 0f);
            p.FingerL = V(0.25f, 0.1f, 1f); p.FingerR = V(-0.25f, 0.1f, 1f);
            p.ElbowL = V(-0.8f, -0.5f, -0.6f); p.ElbowR = V(0.8f, -0.5f, -0.6f);
            p.Apart = 0.075f;
            p.Stride = 0.05f;
            return p;
        }

        static PlayerPose Easy(float t)
        {
            var p = PlayerPose.Standing(default, 0f);
            float b = Mathf.Sin(t * 1.7f);
            p.Crouch = 0.010f + 0.004f * b;
            p.Torso = V(1.5f + b, 0f, 1.5f * Mathf.Sin(t * 0.8f));
            p.Apart = 0.02f;
            return p;
        }

        /// <summary>A dig: both forearms one plank, the knees do the work. <paramref name="up"/>: it lifts through the ball.</summary>
        static PlayerPose Dig(float up)
        {
            var p = PlayerPose.Standing(default, 0f);
            p.Crouch = Mathf.Lerp(0.225f, 0.085f, up);
            p.Torso = V(Mathf.Lerp(27f, 13f, up), 0f, 0f);
            var hand = Vector3.Lerp(V(0.030f, 0.350f, 0.45f), V(0.030f, 0.62f, 0.48f), up);
            p.HandR = hand; p.HandL = V(-hand.x, hand.y, hand.z);
            p.PalmL = V(1f, 0.25f, 0f); p.PalmR = V(-1f, 0.25f, 0f);
            p.FingerL = V(0.10f, -0.50f, 1f); p.FingerR = V(-0.10f, -0.50f, 1f);
            p.ElbowL = V(-0.25f, -1f, 0f); p.ElbowR = V(0.25f, -1f, 0f);
            p.Apart = 0.095f;
            p.Stride = 0.12f;
            return p;
        }

        /// <summary>A set: ten fingers under the ball over the forehead, then the whole body goes up after it.</summary>
        static PlayerPose Setting(float push, Vector3 ball)
        {
            var p = PlayerPose.Standing(default, 0f);
            p.Crouch = Mathf.Lerp(0.045f, -0.065f, push);
            p.Torso = V(Mathf.Lerp(-4f, -7f, push), 0f, 0f);
            float x = Mathf.Clamp(ball.x, -0.12f, 0.12f), z = Mathf.Clamp(ball.z, -0.05f, 0.16f);
            var at = Vector3.Lerp(V(x, 1.40f, z), V(x, 1.50f, z + 0.05f), push);
            p.HandL = at + V(-0.135f, 0f, -0.05f); p.HandR = at + V(0.135f, 0f, -0.05f);
            p.PalmL = V(0.75f, 0.45f, 0.5f); p.PalmR = V(-0.75f, 0.45f, 0.5f);
            p.FingerL = Vector3.Slerp(V(0.15f, 1f, -0.25f), V(0.10f, 1f, 0.55f), push); p.FingerR = Vector3.Slerp(V(-0.15f, 1f, -0.25f), V(-0.10f, 1f, 0.55f), push);
            p.ElbowL = V(-1f, -0.35f, 0.35f); p.ElbowR = V(1f, -0.35f, 0.35f);
            p.Apart = 0.045f;
            p.Stride = 0.08f;
            return p;
        }

        /// <summary>The last step before a jump.</summary>
        static PlayerPose Gather()
        {
            var p = PlayerPose.Standing(default, 0f);
            p.Crouch = 0.20f;
            p.Torso = V(34f, 0f, 0f);
            p.HandL = V(-0.23f, 0.66f, -0.27f); p.HandR = V(0.23f, 0.66f, -0.27f);
            p.PalmL = p.PalmR = V(0f, 0.4f, -1f);
            p.FingerL = p.FingerR = V(0f, -0.5f, -1f);
            p.ElbowL = V(-0.4f, 0.6f, -1f); p.ElbowR = V(0.4f, 0.6f, -1f);
            p.Stride = 0.14f;
            return p;
        }

        /// <summary>Drawn like a bow: the hitting arm back over the shoulder, the other one at the ball.</summary>
        static PlayerPose Cocked(Vector3 ball, bool right, float much)
        {
            float s = right ? 1f : -1f;
            var p = PlayerPose.Standing(default, 0f);
            p.Torso = V(-15f * much, s * 36f * much, -s * 7f * much);
            var hit = V(s * 0.27f, 1.17f, -0.17f);
            var aim = V(-s * 0.16f + 0.3f * Mathf.Clamp(ball.x, -0.4f, 0.4f), 1.30f, 0.22f);
            Side(ref p, right, hit, V(0f, 0.2f, 1f), V(0f, 1f, -0.55f), V(s * 0.75f, 0.55f, -0.6f));
            Side(ref p, !right, aim, V(s * 0.4f, 0.2f, 1f), V(0f, 1f, 0.35f), V(-s, -0.4f, 0f));
            return p;
        }

        /// <summary>A tip on its way: no bow, the hand comes softly from above.</summary>
        static PlayerPose Tipping(Vector3 ball)
        {
            var p = PlayerPose.Standing(default, 0f);
            p.Torso = V(5f, 0f, 0f);
            Side(ref p, true, V(0.15f, 1.31f, 0.17f), V(0f, -0.15f, 1f), V(0f, 0.75f, 0.7f), V(1f, -0.3f, 0f));
            Side(ref p, false, V(-0.20f, 0.92f, 0.25f), V(0.6f, 0f, 1f), V(0f, 0.5f, 1f), V(-1f, -0.5f, 0f));
            return p;
        }

        /// <summary>Through the ball and down, the body closing after the arm.</summary>
        static PlayerPose Swing(Vector3 ball, bool right, float since, float much)
        {
            float s = right ? 1f : -1f, k = Smooth(0.045f, 0.20f, since);
            var p = PlayerPose.Standing(default, 0f);
            p.Torso = Vector3.Lerp(V(6f, -s * 6f, -s * 10f), V(12f + 16f * much, -s * 30f * much, 0f), k);
            var shoulder = V(s * VolleyFigure.ShoulderOut, VolleyFigure.ShoulderUp, 0.02f);
            var to = ball - V(0f, 0.02f, VolleyBall.Radius) - shoulder;
            var at = shoulder + Vector3.ClampMagnitude(to, 0.52f) - to.normalized * 0.075f;
            var through = shoulder + V(-s * 0.13f, Mathf.Lerp(0.18f, -0.30f, much), 0.36f);
            var hand = shoulder + Vector3.Slerp(at - shoulder, through - shoulder, k);
            var fingers = Vector3.Slerp(to.normalized, V(-s * 0.1f, -0.8f, 0.8f), k);
            Side(ref p, right, hand, V(0f, -0.35f, 1f), fingers, V(s, 0.35f, -0.35f));
            Side(ref p, !right, Vector3.Lerp(V(-s * 0.21f, 0.96f, 0.23f), V(-s * 0.19f, 0.72f, 0.15f), k), V(s, 0f, 0.2f), V(s * 0.25f, 0.55f, 1f), V(-s * 0.55f, -1f, -0.35f));
            return p;
        }

        /// <summary>A wall of two hands at the net; <paramref name="push"/>: it turns the ball down.</summary>
        static PlayerPose Wall(float push, float crouch)
        {
            var p = PlayerPose.Standing(default, 0f);
            p.Crouch = crouch;
            p.Torso = V(Mathf.Lerp(2f, 13f, push), 0f, 0f);
            float y = Mathf.Lerp(1.385f, 1.31f, push) - crouch * 1.1f, z = Mathf.Lerp(0.11f, 0.27f, push);
            p.HandL = V(-0.115f, y, z); p.HandR = V(0.115f, y, z);
            p.PalmL = V(0.15f, -0.2f, 1f); p.PalmR = V(-0.15f, -0.2f, 1f);
            var f = Vector3.Slerp(V(0f, 1f, 0.12f), V(0f, 0.7f, 0.9f), push);
            p.FingerL = f + V(-0.06f, 0f, 0f); p.FingerR = f + V(0.06f, 0f, 0f);
            p.ElbowL = V(-1f, -0.2f, 0.2f); p.ElbowR = V(1f, -0.2f, 0.2f);
            p.Apart = 0.03f;
            return p;
        }

        /// <summary>It came too hard: the arms fly apart, back on the heels.</summary>
        static PlayerPose Thrown(float k)
        {
            var p = PlayerPose.Standing(default, 0f);
            p.Crouch = 0.06f;
            p.Torso = V(-17f * k, 0f, 0f);
            p.HandL = Vector3.Lerp(V(-0.03f, 0.55f, 0.42f), V(-0.47f, 0.95f, 0.10f), k); p.HandR = Vector3.Lerp(V(0.03f, 0.55f, 0.42f), V(0.47f, 0.95f, 0.10f), k);
            p.PalmL = p.PalmR = V(0f, 0.2f, 1f);
            p.FingerL = V(-0.7f, 0.7f, 0.2f); p.FingerR = V(0.7f, 0.7f, 0.2f);
            p.ElbowL = V(-0.3f, -1f, 0f); p.ElbowR = V(0.3f, -1f, 0f);
            p.Stride = 0.16f * k;
            return p;
        }

        /// <summary>Flat out along the sand toward <paramref name="to"/> (own frame).</summary>
        static PlayerPose Stretched(Vector3 to)
        {
            var p = PlayerPose.Standing(default, 0f);
            p.Tip = Quaternion.AngleAxis(80f, Vector3.Cross(Vector3.up, to));
            p.Crouch = 0.50f;
            p.Torso = V(-9f, 0f, 0f);
            p.Head = V(-42f, 0f, 0f);
            p.HandL = V(-0.07f, 1.35f, 0.03f); p.HandR = V(0.07f, 1.35f, 0.03f);
            p.PalmL = p.PalmR = V(0f, 0.1f, -1f);
            p.FingerL = p.FingerR = V(0f, 1f, 0.1f);
            p.ElbowL = V(-1f, 0f, 0.2f); p.ElbowR = V(1f, 0f, 0.2f);
            p.Air = true;
            p.FootL = V(-0.06f, -0.46f, 0.04f); p.FootR = V(0.05f, -0.40f, -0.16f);
            return p;
        }

        static PlayerPose Joy(float m, int kind, float t, out float air)
        {
            var p = PlayerPose.Standing(default, 0f);
            float w = m * 8.4f, hop = Mathf.Max(0f, Mathf.Sin(w));
            air = 0f;
            switch (kind)
            {
                case 0:     // both arms up, jumping
                    air = 0.20f * hop;
                    p.Crouch = 0.09f * Mathf.Max(0f, -Mathf.Sin(w));
                    p.HandL = V(-0.27f, 1.33f, 0.05f); p.HandR = V(0.27f, 1.33f, 0.05f);
                    p.FingerL = V(-0.2f, 1f, 0f); p.FingerR = V(0.2f, 1f, 0f);
                    p.PalmL = p.PalmR = Vector3.forward;
                    p.Torso = V(-6f, 0f, 5f * Mathf.Sin(w * 0.5f));
                    break;
                case 1:     // a fist drawn in, on one knee nearly
                {
                    float pull = Smooth(0f, 0.16f, Mathf.Repeat(m, 0.75f)) * (1f - Smooth(0.4f, 0.75f, Mathf.Repeat(m, 0.75f)));
                    p.Crouch = 0.05f + 0.10f * pull;
                    p.Torso = V(8f + 12f * pull, -14f * pull, 0f);
                    p.HandR = Vector3.Lerp(V(0.20f, 1.04f, 0.27f), V(0.20f, 0.74f, 0.12f), pull);
                    p.HandL = V(-0.19f, 0.72f, 0.14f);
                    p.PalmR = V(0f, 0.3f, -1f); p.FingerR = V(-0.2f, 1f, 0.3f);
                    p.PalmL = V(1f, 0f, 0f); p.FingerL = V(0.3f, 0.6f, 1f);
                    p.Stride = 0.16f;
                    break;
                }
                default:    // hips from side to side, the hands clapping over the head
                {
                    float clap = Mathf.Abs(Mathf.Sin(m * 7f));
                    p.Torso = V(-3f, 0f, 9f * Mathf.Sin(m * 7f));
                    p.HandL = V(-0.045f - 0.16f * clap, 1.30f, 0.09f); p.HandR = V(0.045f + 0.16f * clap, 1.30f, 0.09f);
                    p.PalmL = Vector3.right; p.PalmR = Vector3.left;
                    p.FingerL = p.FingerR = V(0f, 1f, 0.15f);
                    p.Crouch = 0.03f * clap;
                    p.Apart = 0.04f;
                    break;
                }
            }
            p.ElbowL = V(-1f, -0.3f, 0.1f); p.ElbowR = V(1f, -0.3f, 0.1f);
            return p;
        }

        static PlayerPose Sorry(int kind, float m, float t)
        {
            var p = PlayerPose.Standing(default, 0f);
            float slow = Mathf.Sin(t * 1.6f);
            switch (kind)
            {
                case 0:     // the hands on the head
                    p.HandL = V(-0.155f, 1.30f, 0.02f); p.HandR = V(0.155f, 1.30f, 0.02f);
                    p.PalmL = V(1f, -0.6f, 0f); p.PalmR = V(-1f, -0.6f, 0f);
                    p.FingerL = V(0.7f, 0.6f, 0.1f); p.FingerR = V(-0.7f, 0.6f, 0.1f);
                    p.ElbowL = V(-1f, 0f, 0.25f); p.ElbowR = V(1f, 0f, 0.25f);
                    p.Torso = V(-5f, 0f, 3f * slow);
                    p.Head = V(-8f, 8f * Mathf.Sin(m * 3.4f), 0f);
                    break;
                case 1:     // the hands on the knees
                    p.Crouch = 0.12f;
                    p.Torso = V(44f, 0f, 0f);
                    p.HandL = V(-0.115f, 0.40f, 0.20f); p.HandR = V(0.115f, 0.40f, 0.20f);
                    p.PalmL = p.PalmR = V(0f, -0.4f, -1f);
                    p.FingerL = p.FingerR = V(0f, -1f, 0.3f);
                    p.Apart = 0.06f;
                    p.Head = V(16f + 3f * slow, 0f, 0f);
                    break;
                default:    // the shoulders hang, the head shakes
                    p.Torso = V(11f, 0f, 0f);
                    p.Crouch = 0.025f;
                    p.HandL = V(-0.17f, 0.52f, 0.10f); p.HandR = V(0.17f, 0.52f, 0.10f);
                    p.Head = V(24f, 13f * Mathf.Sin(m * 4.6f) * Mathf.Exp(-m * 0.7f), 0f);
                    break;
            }
            return p;
        }

        static void Side(ref PlayerPose p, bool right, Vector3 hand, Vector3 palm, Vector3 finger, Vector3 elbow)
        {
            if (right) { p.HandR = hand; p.PalmR = palm; p.FingerR = finger; p.ElbowR = elbow; }
            else { p.HandL = hand; p.PalmL = palm; p.FingerL = finger; p.ElbowL = elbow; }
        }
    }
}
