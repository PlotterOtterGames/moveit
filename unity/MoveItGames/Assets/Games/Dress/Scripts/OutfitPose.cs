using System;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Dress
{
    /// <summary>How the thing in the hand is held: along the forearm (a wand, a microphone), upright (an ice cream, flowers), hanging
    /// (a bag), floating on a string (a balloon).</summary>
    public enum HandMode { Along, Upright, Hang, Float }

    /// <summary>
    /// The body the outfit is fitted to, on the screen (pixels, y up): every joint filtered (light One Euro, body
    /// relative: the camera picture is exact, so lag shows as the clothes trailing the body), joints the camera
    /// can't see estimated from the ones it can (knees below the frame, a hidden elbow), and the steadier measures
    /// the rig needs (torso length, the head's size and tilt).
    /// </summary>
    public sealed class OutfitPose
    {
        // template proportions (art/dress/kit.py)
        public const float TemplateEyes = 0.128f, TemplateHeadWidth = 0.30f, TemplateEyeY = -0.47f;

        public float MinCutoff = 1.5f, Beta = 6f;
        /// <summary>The joints come smoothed already (<see cref="OutfitTracker"/>): no filter of their own.</summary>
        public bool Prefiltered;

        public readonly Vector2[] J = new Vector2[Skeleton.JointCount];
        /// <summary>How sure each joint is (0..1, smoothed): rigs fade sleeves and hand items with it.</summary>
        public readonly float[] Seen = new float[Skeleton.JointCount];
        public bool Valid { get; private set; }

        /// <summary>Torso length on screen (pixels): one template unit.</summary>
        public float T { get; private set; }
        public Vector2 ShoulderC => (J[(int)Joint.LeftShoulder] + J[(int)Joint.RightShoulder]) * 0.5f;
        public Vector2 HipC => (J[(int)Joint.LeftHip] + J[(int)Joint.RightHip]) * 0.5f;
        /// <summary>Unit vector down the torso (shoulders to hips).</summary>
        public Vector2 Down { get; private set; } = Vector2.down;
        public float ShoulderAngle { get; private set; }
        /// <summary>The middle between the eyes.</summary>
        public Vector2 HeadCenter { get; private set; }
        /// <summary>The head's turning axis: behind the eyes, so a turned face slides across the head.</summary>
        public Vector2 SkullCenter { get; private set; }
        public float HeadRoll { get; private set; }
        /// <summary>Pixels per template unit for the head (from the head's width when facing the camera).</summary>
        public float HeadScale { get; private set; }
        /// <summary>The body's turn (radians, 0 = facing the camera, + = the chest turns toward the screen's right).</summary>
        public float Yaw { get; private set; }
        /// <summary>The head's own turn (same sign), from the nose against the ears.</summary>
        public float HeadYaw { get; private set; }
        /// <summary>Half the shoulder and hip widths as they are when facing the camera (pixels): the clothes keep these
        /// and the turn narrows them, so a turn or raised arms (shoulders come closer) don't shrink a dress.</summary>
        public float FrontShoulderHalf => _frontShoulders * T;
        public float FrontHipHalf => _frontHips * T;
        /// <summary>Unit vector across the body toward the screen's right: across the torso's axis, following the
        /// shoulder line's tilt while it can be trusted (facing the camera).</summary>
        public Vector2 Across { get; private set; } = Vector2.right;

        /// <summary>Template units (torso lengths) from the head's axis to the eyes.</summary>
        public const float EyeDepth = 0.15f;

        readonly OneEuroFilter3[] _filters = new OneEuroFilter3[Skeleton.JointCount];
        readonly Vector2[] _good = new Vector2[Skeleton.JointCount];
        readonly bool[] _hasGood = new bool[Skeleton.JointCount];
        readonly OneEuroFilter _torso = new OneEuroFilter(0.6f, 0.5f), _roll = new OneEuroFilter(1.2f, 0.8f),
            _shoulder = new OneEuroFilter(1.2f, 0.8f), _yaw = new OneEuroFilter(1.0f, 0.6f), _headYaw = new OneEuroFilter(1.5f, 0.6f);
        float _headRatio, _frontShoulders, _frontHips, _yawSign = 1f;

        public OutfitPose()
        {
            for (int i = 0; i < _filters.Length; i++) _filters[i] = new OneEuroFilter3(MinCutoff, Beta);
        }

        public void Reset()
        {
            Valid = false;
            foreach (var f in _filters) f.Reset();
            _torso.Reset();
            _roll.Reset();
            _shoulder.Reset();
            _yaw.Reset();
            _headYaw.Reset();
            Array.Clear(_hasGood, 0, _hasGood.Length);
            Array.Clear(Seen, 0, Seen.Length);
            _headRatio = _frontShoulders = _frontHips = 0f;
            Yaw = HeadYaw = 0f;
        }

        /// <summary>
        /// A new body sample on the screen: joints (pixels, y up), visibilities, seconds since the last one, and the
        /// body's turn from the camera AI's depth estimates (<see cref="WorldYaw"/>) when it has them (NaN: guessed
        /// from the shoulders' width and where the nose is).
        /// </summary>
        public void Update(Vector2[] joints, float[] visibility, float dt, float worldYaw = float.NaN)
        {
            _worldYaw = worldYaw;
            float rawTorso = Vector2.Distance(Mid(joints, Joint.LeftShoulder, Joint.RightShoulder), Mid(joints, Joint.LeftHip, Joint.RightHip));
            bool torsoSeen = visibility[(int)Joint.LeftShoulder] > 0.3f && visibility[(int)Joint.RightShoulder] > 0.3f;
            if (!Valid && (!torsoSeen || rawTorso < 4f)) return;
            T = !Valid ? rawTorso : _torso.Filter(torsoSeen && rawTorso > 4f ? rawTorso : T, dt, Mathf.Max(T, 1f));
            float scale = Mathf.Max(T, 1f);
            for (int i = 0; i < Skeleton.JointCount; i++)
            {
                bool seen = visibility[i] >= 0.4f;
                Seen[i] = !Valid ? (seen ? 1f : 0f) : Mathf.MoveTowards(Seen[i], seen ? 1f : 0f, dt / 0.15f);
                if (!seen) continue;
                _good[i] = Prefiltered ? joints[i] : _filters[i].Filter(joints[i], dt, scale);
                _hasGood[i] = true;
            }
            Valid = true;
            Estimate();
            Derive(dt);
        }

        /// <summary>Joints that were never seen, or not for a while, come from the body's proportions.</summary>
        void Estimate()
        {
            Vector2 E(Joint j) => _hasGood[(int)j] ? _good[(int)j] : default;
            Vector2 ls = E(Joint.LeftShoulder), rs = E(Joint.RightShoulder);
            if (!_hasGood[(int)Joint.LeftHip] || !_hasGood[(int)Joint.RightHip])
            {
                Vector2 c = (ls + rs) * 0.5f, side = (rs - ls) * 0.3f;
                Put(Joint.LeftHip, c + Vector2.down * T - side, 0f);
                Put(Joint.RightHip, c + Vector2.down * T + side, 0f);
            }
            Blend(Joint.LeftShoulder, ls);
            Blend(Joint.RightShoulder, rs);
            Blend(Joint.LeftHip, E(Joint.LeftHip));
            Blend(Joint.RightHip, E(Joint.RightHip));
            Vector2 sc = (J[(int)Joint.LeftShoulder] + J[(int)Joint.RightShoulder]) * 0.5f;
            Vector2 hc = (J[(int)Joint.LeftHip] + J[(int)Joint.RightHip]) * 0.5f;
            Vector2 down = (hc - sc).sqrMagnitude > 1f ? (hc - sc).normalized : Vector2.down;
            Vector2 across = new Vector2(-down.y, down.x);         // toward the screen's right when upright
            if (Vector2.Dot(across, J[(int)Joint.RightShoulder] - J[(int)Joint.LeftShoulder]) < 0) across = -across;
            // arms: an elbow hangs below its shoulder, a wrist carries on along the upper arm
            foreach (var (s, e, w, sign) in new[] { (Joint.LeftShoulder, Joint.LeftElbow, Joint.LeftWrist, -1f), (Joint.RightShoulder, Joint.RightElbow, Joint.RightWrist, 1f) })
            {
                Vector2 elbowGuess = J[(int)s] + down * (0.64f * T) + across * (sign * 0.1f * T);
                Blend(e, elbowGuess, true);
                Vector2 upper = J[(int)e] - J[(int)s];
                Vector2 wristGuess = J[(int)e] + (upper.sqrMagnitude > 1f ? upper.normalized : down) * (0.57f * T);
                Blend(w, wristGuess, true);
            }
            // legs: knees below the hips, ankles below the knees
            foreach (var (h, k, a) in new[] { (Joint.LeftHip, Joint.LeftKnee, Joint.LeftAnkle), (Joint.RightHip, Joint.RightKnee, Joint.RightAnkle) })
            {
                Blend(k, J[(int)h] + down * (0.92f * T), true);
                Vector2 thigh = J[(int)k] - J[(int)h];
                Blend(a, J[(int)k] + (thigh.sqrMagnitude > 1f ? thigh.normalized : down) * (0.93f * T), true);
            }
            // the face: eyes and ears above the shoulders when they can't be seen
            Vector2 up = -down;
            Blend(Joint.Nose, sc + up * (0.38f * T), true);
            Blend(Joint.LeftEye, sc + up * (0.47f * T) - across * (0.064f * T), true);
            Blend(Joint.RightEye, sc + up * (0.47f * T) + across * (0.064f * T), true);
            Blend(Joint.LeftEar, sc + up * (0.43f * T) - across * (0.15f * T), true);
            Blend(Joint.RightEar, sc + up * (0.43f * T) + across * (0.15f * T), true);
        }

        /// <summary>The joint's filtered sample where it is seen, faded toward <paramref name="guess"/> where it isn't.</summary>
        void Blend(Joint j, Vector2 guess, bool guessed = false)
        {
            int i = (int)j;
            if (!guessed)
            {
                J[i] = _hasGood[i] ? _good[i] : guess;
                return;
            }
            J[i] = _hasGood[i] ? Vector2.Lerp(guess, _good[i], Seen[i]) : guess;
        }

        void Put(Joint j, Vector2 p, float seen)
        {
            _good[(int)j] = p;
            _hasGood[(int)j] = true;
            Seen[(int)j] = seen;
        }

        void Derive(float dt)
        {
            Vector2 sc = ShoulderC, hc = HipC;
            Down = (hc - sc).sqrMagnitude > 1f ? (hc - sc).normalized : Vector2.down;
            Vector2 axisAcross = new Vector2(-Down.y, Down.x);    // the screen's right for an upright body
            Vector2 sh = J[(int)Joint.RightShoulder] - J[(int)Joint.LeftShoulder];
            Vector2 hp = J[(int)Joint.RightHip] - J[(int)Joint.LeftHip];

            // How wide shoulders and hips are when facing the camera, in torso lengths (stepping closer changes nothing):
            // a wider measure is taken at once (facing again), a narrower one only very slowly (a new pose of a player).
            float sr = 0.5f * sh.magnitude / Mathf.Max(T, 1f), hr = 0.5f * hp.magnitude / Mathf.Max(T, 1f);
            _frontShoulders = Front(_frontShoulders, sr, 0.25f, 0.6f, dt);
            _frontHips = Front(_frontHips, hr, 0.12f, 0.42f, dt);

            // The turn: from the depth of the shoulders and hips when the camera AI gives it, else from how narrow the
            // shoulders look and which way the nose has gone (a narrow chest with the nose in the middle is raised arms)
            float yaw;
            if (!float.IsNaN(_worldYaw)) yaw = _worldYaw;
            else
            {
                float c = Mathf.Clamp01(sr / (0.9f * Mathf.Max(_frontShoulders, 0.05f)));
                float nose = Vector2.Dot(J[(int)Joint.Nose] - sc, axisAcross) / Mathf.Max(T, 1f);
                if (Mathf.Abs(nose) > 0.05f) _yawSign = Mathf.Sign(nose);
                float evidence = Mathf.Max(Smooth(0.03f, 0.11f, Mathf.Abs(nose)), c < 0.45f ? 1f : 0f);
                yaw = _yawSign * Mathf.Acos(c) * evidence;
            }
            Yaw = _yaw.Filter(Unwrap(Facing(yaw, FrontYaw), Yaw), dt);

            // Across the body: the shoulder line while it is long and points the right way, else across the torso axis
            float trust = Mathf.Clamp01(Mathf.Cos(Yaw)) * Smooth(0.5f, 0.8f, sr / Mathf.Max(_frontShoulders, 0.05f));
            Vector2 line = sh.sqrMagnitude > 1f && Vector2.Dot(sh, axisAcross) > 0f ? sh.normalized : axisAcross;
            Across = Vector2.Lerp(axisAcross, line, trust * 0.8f).normalized;
            ShoulderAngle = _shoulder.Filter(Unwrap(Mathf.Atan2(Across.y, Across.x), ShoulderAngle), dt);

            Vector2 le = J[(int)Joint.LeftEye], re = J[(int)Joint.RightEye];
            Vector2 lr = J[(int)Joint.LeftEar], rr = J[(int)Joint.RightEar];
            HeadCenter = (le + re) * 0.5f;
            // seen from behind the eye and ear lines point to the screen's left: the head's roll is taken within 90
            // degrees of the shoulders (a head can't be upside down on them)
            Vector2 eyeLine = re - le, earLine = rr - lr;
            if (Vector2.Dot(eyeLine, Across) < 0f) eyeLine = -eyeLine;
            if (Vector2.Dot(earLine, Across) < 0f) earLine = -earLine;
            float roll = Mathf.Atan2(eyeLine.y, eyeLine.x);
            if (Seen[(int)Joint.LeftEar] > 0.5f && Seen[(int)Joint.RightEar] > 0.5f)
                roll = Mathf.Atan2(eyeLine.y + earLine.y, eyeLine.x + earLine.x);
            // The head's width: from the eyes (the pose model's steadiest face points; its ears sit ~1.9 eye spacings apart,
            // narrower than the head), as a share of the torso learnt slowly while the face and the body are toward the
            // camera. A turn narrows the eyes and a lean toward the camera makes the head look bigger: neither resizes a
            // crown any more (before, the widest measure of the last ~25 s was kept: one lean or noisy frame made every hat
            // too big and too high, players saw hats floating above their heads). Children's heads are a bigger share.
            float eyes = eyeLine.magnitude;
            float ratio = Mathf.Clamp(eyes * (TemplateHeadWidth / TemplateEyes) / Mathf.Max(T, 1f), 0.22f, 0.62f);
            bool facing = Mathf.Abs(HeadYaw) < 0.3f && Mathf.Abs(Mathf.Sin(Yaw)) < 0.4f && Mathf.Cos(Yaw) > 0f &&
                          Seen[(int)Joint.LeftEye] > 0.6f && Seen[(int)Joint.RightEye] > 0.6f;
            if (_headRatio <= 0f) _headRatio = ratio;
            else if (facing) _headRatio = Mathf.Lerp(_headRatio, ratio, 1f - Mathf.Exp(-dt / 1.2f));
            float frontHead = _headRatio * T;
            HeadScale = frontHead / TemplateHeadWidth;
            // a turned head's eye line gets short and unreliable: lean on the body's tilt then
            float eyeTrust = Smooth(0.25f, 0.6f, eyes / Mathf.Max(frontHead * TemplateEyes / TemplateHeadWidth, 1f));
            roll = ShoulderAngle + (Unwrap(roll, ShoulderAngle) - ShoulderAngle) * eyeTrust;
            HeadRoll = _roll.Filter(Unwrap(roll, HeadRoll), dt);

            // The head's turn: the nose sits about 0.62 head widths in front of the ears, so its offset from their middle
            // gives the angle; the head's axis is then behind the eyes by their depth
            Vector2 headAcross = new Vector2(Mathf.Cos(HeadRoll), Mathf.Sin(HeadRoll));
            float noseOff = Vector2.Dot(J[(int)Joint.Nose] - (lr + rr) * 0.5f, headAcross);
            float headYaw = Facing(Mathf.Clamp(Mathf.Asin(Mathf.Clamp(noseOff / (0.62f * Mathf.Max(frontHead, 1f)), -1f, 1f)), -1.4f, 1.4f), FrontHeadYaw);
            // the nose can't tell a face turned 45 degrees from the back of a head turned 135: the body's turn can
            if (Mathf.Cos(Yaw) < 0f) headYaw = Mathf.Sign(Yaw) * Mathf.PI - headYaw;
            HeadYaw = _headYaw.Filter(Unwrap(headYaw + Mathf.Round((Yaw - headYaw) / (2f * Mathf.PI)) * 2f * Mathf.PI, HeadYaw), dt);
            SkullCenter = HeadCenter - headAcross * (HeadScale * EyeDepth * Mathf.Sin(HeadYaw));
        }

        float _worldYaw = float.NaN;

        /// <summary>Turns smaller than this (radians) read as facing the camera: the pose model's few degrees of noise
        /// and the slant of someone standing off the camera's axis would otherwise slide the clothes sideways (measured on
        /// a box recording: -5 degrees +- 3 facing the camera).</summary>
        public float FrontYaw = 0.26f, FrontHeadYaw = 0.21f;

        /// <summary>A soft dead zone round facing the camera: nothing below <paramref name="dead"/>, then the angle less
        /// the dead zone, the full angle again from 2.6 times it (a real turn keeps its size).</summary>
        public static float Facing(float yaw, float dead)
        {
            float a = yaw;
            while (a > Mathf.PI) a -= 2f * Mathf.PI;
            while (a < -Mathf.PI) a += 2f * Mathf.PI;
            float m = Mathf.Abs(a);
            float give = dead * (1f - Smooth(1.6f * dead, 2.6f * dead, m));
            return Mathf.Sign(a) * Mathf.Max(0f, m - give);
        }

        static float Front(float current, float sample, float min, float max, float dt)
        {
            sample = Mathf.Clamp(sample, min, max);
            if (current <= 0f) return sample;
            return Mathf.Lerp(current, sample, 1f - Mathf.Exp(-dt / (sample > current ? 0.15f : 25f)));
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// The body's turn from the camera AI's world joints (metres, mirrored like the view, z = depth with negative
        /// toward the camera): the shoulders' and hips' left-to-right vectors seen from above.
        /// </summary>
        public static float WorldYaw(Vector3 leftShoulder, Vector3 rightShoulder, Vector3 leftHip, Vector3 rightHip)
        {
            Vector3 v = (rightShoulder - leftShoulder) + 0.6f * (rightHip - leftHip);
            return Mathf.Atan2(v.z, v.x);
        }

        static float Unwrap(float angle, float reference)
        {
            while (angle - reference > Mathf.PI) angle -= 2f * Mathf.PI;
            while (angle - reference < -Mathf.PI) angle += 2f * Mathf.PI;
            return angle;
        }

        static Vector2 Mid(Vector2[] j, Joint a, Joint b) => (j[(int)a] + j[(int)b]) * 0.5f;

        /// <summary>
        /// The paper doll's pose (nobody in front of the camera): the template body standing at <paramref name="center"/>
        /// (shoulder centre, pixels), <paramref name="t"/> pixels per torso length, breathing and swaying a little.
        /// </summary>
        public static void DollJoints(Vector2 center, float t, float time, Vector2[] joints, float[] visibility)
        {
            float sway = Mathf.Sin(time * 1.4f) * 0.025f, breathe = Mathf.Sin(time * 2.1f) * 0.012f;
            float swing = Mathf.Sin(time * 1.4f + 0.6f) * 0.04f, tilt = Mathf.Sin(time * 0.9f) * 0.05f;
            Vector2 P(float x, float y) => center + new Vector2((x + sway * (1f - y * 0.2f)) * t, -(y - breathe * (y < 0.5f ? 1f : 0f)) * t);
            Set(Joint.LeftShoulder, P(-0.40f, 0f));
            Set(Joint.RightShoulder, P(0.40f, 0f));
            Set(Joint.LeftElbow, P(-0.50f - swing, 0.63f));
            Set(Joint.RightElbow, P(0.50f + swing, 0.63f));
            Set(Joint.LeftWrist, P(-0.55f - swing * 1.6f, 1.19f));
            Set(Joint.RightWrist, P(0.55f + swing * 1.6f, 1.19f));
            Set(Joint.LeftHip, P(-0.24f, 1.0f));
            Set(Joint.RightHip, P(0.24f, 1.0f));
            Set(Joint.LeftKnee, P(-0.25f, 1.92f));
            Set(Joint.RightKnee, P(0.25f, 1.92f));
            Set(Joint.LeftAnkle, P(-0.25f, 2.85f));
            Set(Joint.RightAnkle, P(0.25f, 2.85f));
            Vector2 head = P(0f, -0.47f);
            float c = Mathf.Cos(tilt), s = Mathf.Sin(tilt);
            Vector2 H(float x, float y)
            {
                Vector2 d = new Vector2(x * t, -(y + 0.47f) * t);
                return head + new Vector2(d.x * c - d.y * s, d.x * s + d.y * c);
            }
            Set(Joint.Nose, H(0f, -0.38f));
            Set(Joint.LeftEye, H(-0.064f, -0.47f));
            Set(Joint.RightEye, H(0.064f, -0.47f));
            Set(Joint.LeftEar, H(-0.15f, -0.43f));
            Set(Joint.RightEar, H(0.15f, -0.43f));

            void Set(Joint j, Vector2 p)
            {
                joints[(int)j] = p;
                visibility[(int)j] = 1f;
            }
        }
    }

    /// <summary>
    /// The outfit's secondary motion (on the frame clock): skirts and capes lag and swing when the body moves, hair
    /// sways, wings flap (faster when the arms move), a bag swings from the hand, a balloon floats on its string.
    /// </summary>
    public sealed class OutfitMotion
    {
        public Vector2 Skirt { get; private set; }
        public Vector2 Cape { get; private set; }
        public Vector2 Hair { get; private set; }
        public float Flap { get; private set; }
        public float Time { get; private set; }

        readonly Spring _skirt = new Spring(1.7f, 0.22f), _cape = new Spring(1.1f, 0.3f), _hair = new Spring(1.9f, 0.25f);
        readonly Pendulum[] _bag = { new Pendulum(), new Pendulum() }, _balloon = { new Pendulum(), new Pendulum() };
        float _phase, _armSpeed;
        Vector2 _lastLeft, _lastRight;
        bool _started;

        public void Reset()
        {
            _skirt.Reset();
            _cape.Reset();
            _hair.Reset();
            foreach (var p in _bag) p.Reset();
            foreach (var p in _balloon) p.Reset();
            _started = false;
        }

        public void Update(OutfitPose pose, float dt)
        {
            if (!pose.Valid || dt <= 0f) return;
            dt = Mathf.Min(dt, 0.05f);
            Time += dt;
            float t = pose.T;
            Skirt = Vector2.ClampMagnitude(_skirt.Step(pose.HipC, dt), 0.35f * t);
            Cape = Vector2.ClampMagnitude(_cape.Step(pose.ShoulderC, dt), 0.55f * t)
                   + new Vector2(Mathf.Sin(Time * 2.3f) * 0.03f * t, 0f);
            Hair = Vector2.ClampMagnitude(_hair.Step(pose.HeadCenter, dt), 0.25f * t);

            Vector2 l = pose.J[(int)Joint.LeftWrist], r = pose.J[(int)Joint.RightWrist];
            if (_started)
            {
                float speed = ((l - _lastLeft).magnitude + (r - _lastRight).magnitude) / (dt * Mathf.Max(t, 1f));
                _armSpeed = Mathf.Lerp(_armSpeed, speed, 1f - Mathf.Exp(-dt / 0.3f));
            }
            _lastLeft = l;
            _lastRight = r;
            _started = true;
            _phase += dt * 2f * Mathf.PI * (0.7f + Mathf.Min(_armSpeed, 4f) * 0.45f);
            Flap = Mathf.Sin(_phase);
            for (int side = 0; side < 2; side++)
            {
                Vector2 grip = Grip(pose, side == 1);
                _bag[side].Step(grip, 0.30f * t, new Vector2(0f, -21f * t), 0.985f, dt);
                // helium: it pulls up hard, and the air brakes it; a little out to its own side, away from the face
                _balloon[side].Step(grip, BalloonString * t, new Vector2((side == 1 ? 3.5f : -3.5f) * t + Mathf.Sin(Time * 0.8f + side) * 2f * t, 30f * t), 0.90f, dt);
            }
        }

        /// <summary>Where a hand holds things: the palm, a quarter forearm past the wrist.</summary>
        public static Vector2 Grip(OutfitPose pose, bool right)
        {
            Vector2 w = pose.J[(int)(right ? Joint.RightWrist : Joint.LeftWrist)];
            Vector2 e = pose.J[(int)(right ? Joint.RightElbow : Joint.LeftElbow)];
            return w + (w - e) * 0.25f;
        }

        /// <summary>Which way a bag hangs from the hand: down, swinging at most ~35 degrees however fast the hand goes.</summary>
        public Vector2 BagDirection(bool right)
        {
            Vector2 d = _bag[right ? 1 : 0].Direction;
            float swing = Mathf.Atan2(d.x, Mathf.Max(-d.y, 0.05f));
            swing = 0.6f * (float)System.Math.Tanh(swing / 0.6f);
            return new Vector2(Mathf.Sin(swing), -Mathf.Cos(swing));
        }

        const float BalloonString = 1.0f;

        /// <summary>Where the balloon's knot is: over the hand, tipping at most ~35 degrees however fast the hand goes.</summary>
        public Vector2 BalloonPosition(bool right)
        {
            var p = _balloon[right ? 1 : 0];
            Vector2 d = p.Direction;
            float tip = Mathf.Atan2(d.x, Mathf.Max(d.y, 0.05f));
            tip = 0.6f * (float)System.Math.Tanh(tip / 0.6f);
            return p.Anchor + new Vector2(Mathf.Sin(tip), Mathf.Cos(tip)) * p.Length;
        }

        /// <summary>A damped spring: the offset of a point that lags behind a moving anchor.</summary>
        sealed class Spring
        {
            readonly float _omega, _zeta;
            Vector2 _pos, _vel;
            bool _init;

            public Spring(float hz, float damping)
            {
                _omega = 2f * Mathf.PI * hz;
                _zeta = damping;
            }

            public void Reset() => _init = false;

            public Vector2 Step(Vector2 anchor, float dt)
            {
                if (!_init)
                {
                    _pos = anchor;
                    _vel = Vector2.zero;
                    _init = true;
                }
                Vector2 acc = (anchor - _pos) * (_omega * _omega) - _vel * (2f * _zeta * _omega);
                _vel += acc * dt;
                _pos += _vel * dt;
                return _pos - anchor;
            }
        }

        /// <summary>A weight on a string from a moving point (Verlet): a bag hangs and swings, a balloon floats.</summary>
        sealed class Pendulum
        {
            Vector2 _end, _prev;
            bool _init;
            public Vector2 Direction { get; private set; } = Vector2.down;
            public Vector2 Anchor { get; private set; }
            public float Length { get; private set; }

            public void Reset() => _init = false;

            public void Step(Vector2 anchor, float length, Vector2 gravity, float keep, float dt)
            {
                if (!_init)
                {
                    _end = _prev = anchor + gravity.normalized * length;
                    _init = true;
                }
                Anchor = anchor;
                Length = length;
                Vector2 v = (_end - _prev) * Mathf.Pow(keep, dt * 60f);        // (the same at 30 pictures a second as at 60)
                _prev = _end;
                _end += v + gravity * (dt * dt);
                Vector2 d = _end - anchor;
                Direction = d.sqrMagnitude > 1e-4f ? d.normalized : gravity.normalized;
                _end = anchor + Direction * length;
            }
        }
    }
}
