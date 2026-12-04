using System;
using System.Collections.Generic;
using MoveIt.Games.Tennis;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Sword
{
    /// <summary>A cut the camera saw: when (capture time), what kind, which way it went, how fast.</summary>
    public struct SwordCut
    {
        public double Time;
        public Cut Cut;
        /// <summary>Which way the sword hand went on the (mirrored) screen: x = the screen's right, y = up. Unit length.</summary>
        public Vector2 Direction;
        /// <summary>Torso lengths a second.</summary>
        public float Speed;
        /// <summary>A slash's travel: -1 = from the player's screen's left (moving right), 1 = from the right.</summary>
        public int From;
    }

    /// <summary>
    /// Reads Shpata!'s moves from a front camera (2026-11-24 overhaul), forgiving and robust against the pose model's
    /// glitches like Superboks!'s moves and Tenis!'s swings:
    /// <list type="bullet">
    /// <item><b>Cuts</b>: the sword hand's quick moves (Tenis!'s <see cref="SwingDetector"/>: raw samples, a median of
    /// three, glitches told from moves). Across = a slash, down = a chop; down with the other hand coming down beside it
    /// = a two-handed chop (<see cref="Cut.Cleave"/>). A quick move up is the sword being raised for a chop: no cut. The
    /// other hand never cuts (it holds the shield).</item>
    /// <item><b>The shield</b> (the other hand, median of three, held <see cref="PoseSamples"/> samples): over the head =
    /// held flat (<see cref="Guard.High"/>, stops chops), in front of the chest or face = upright (<see cref="Guard.Front"/>,
    /// stops slashes and thrusts).</item>
    /// <item><b>Leaning</b> and <b>ducking</b> as Superboks!'s (the shoulders over the hips or away from where the player
    /// stands; the shoulders lower than where they stand); <b>jumping</b>: the shoulders and the hips both up from where
    /// they stand.</item>
    /// <item><b>Both arms up</b> (the wrists well above the head): the super.</item>
    /// </list>
    /// In torso lengths, so the same numbers fit a child and an adult at any distance. The poses come out a sample late
    /// (the median), <see cref="Settled"/> says up to when. Pure logic: tests feed it simulated bodies.
    /// </summary>
    public sealed class DuelMoves
    {
        /// <summary>A lean: the shoulders' middle this far (torso lengths) out over the hips' middle, on (and off).</summary>
        public float TiltOn = 0.2f, TiltOff = 0.12f;
        /// <summary>...or this far from where the player stands.</summary>
        public float ShiftOn = 0.32f, ShiftOff = 0.18f;
        /// <summary>A duck: the shoulders this far below where they stand (on, off).</summary>
        public float DuckOn = 0.28f, DuckOff = 0.16f;
        /// <summary>A jump: the shoulders this far above where they stand (on, off), the hips at least
        /// <see cref="JumpHips"/>.</summary>
        public float JumpOn = 0.14f, JumpOff = 0.07f, JumpHips = 0.09f;
        /// <summary>The shield held flat over the head: its wrist this far above the shoulders' line.</summary>
        public float ShieldHigh = 0.42f;
        /// <summary>The shield upright in front: its wrist between <see cref="ShieldLow"/> and <see cref="ShieldHigh"/> above
        /// the shoulders' line, within <see cref="ShieldAcross"/> of their middle.</summary>
        public float ShieldLow = -0.42f, ShieldAcross = 0.75f;
        /// <summary>Both arms up: both wrists this far above the shoulders' line.</summary>
        public float ArmsUpAbove = 0.75f;
        /// <summary>A pose counts once seen in this many samples in a row (after the median).</summary>
        public int PoseSamples = 2;
        public float PoseVisibility = 0.25f;
        /// <summary>A cut's direction: more down than this share = a chop, more up than <see cref="RaiseShare"/> = the sword
        /// raised (no cut).</summary>
        public float ChopShare = 0.6f, RaiseShare = 0.55f;
        /// <summary>A two-handed chop: the other wrist within this of the sword's (torso lengths) and gone down at least
        /// <see cref="CleaveDrop"/> over the last <see cref="CleaveWindow"/> s.</summary>
        public float CleaveNear = 0.6f, CleaveDrop = 0.2f, CleaveWindow = 0.25f;
        /// <summary>A cut is a move at least this fast (torso lengths a second; a child's lazy swing ~4, getting the sword
        /// ready ~1-2): slower is the hand moving.</summary>
        public float CutSpeed = 2.6f;
        /// <summary>The way back: within this long (s) after a cut, the sword hand going back the other way slower than this
        /// share of the cut's speed is bringing the sword back, not a cut (a quick backhand after a forehand still is one).</summary>
        public float BackSeconds = 0.8f, BackSpeedShare = 0.6f;
        /// <summary>Where the player stands follows them at this rate (per second), and this rate while leaning, ducking or
        /// jumping.</summary>
        public float Follow = 0.8f, FollowAway = 0.45f;

        /// <summary>A torso length in the duel's metres (<see cref="DuelPose.HeadX"/>): an adult's is about half a metre.</summary>
        public const float MetresPerTorso = 0.5f;

        readonly SwingDetector _swings = new SwingDetector { VerticalLimit = 0f };
        bool _rightHanded = true;

        /// <summary>The sword is in the right hand (else the left: the shield in the other).</summary>
        public bool RightHanded
        {
            get => _rightHanded;
            set
            {
                _rightHanded = value;
                _swings.RightHanded = value;
            }
        }

        public SwingDetector Swings => _swings;

        static readonly Joint[] Used =
        {
            Joint.LeftShoulder, Joint.RightShoulder, Joint.LeftElbow, Joint.RightElbow, Joint.LeftWrist, Joint.RightWrist,
            Joint.LeftHip, Joint.RightHip,
        };

        // the last three samples of each joint used (picture, visibility) and their times
        readonly double[] _t = new double[3];
        readonly Vector3[,] _p = new Vector3[3, Skeleton.JointCount];
        readonly float[,] _v = new float[3, Skeleton.JointCount];
        int _count;
        readonly Vector3[] _mp = new Vector3[Skeleton.JointCount];
        readonly float[] _mv = new float[Skeleton.JointCount];
        // the shield wrist's medians of the last moments (for the two-handed chop)
        readonly List<(double time, Vector2 shield, Vector2 sword)> _hands = new List<(double, Vector2, Vector2)>();

        bool _based;
        float _torso, _baseX, _baseY, _baseHipsY;
        int _highRun, _frontRun, _upRun;
        double _lastAt = double.NegativeInfinity;

        /// <summary>The pose now (counted).</summary>
        public DuelPose Pose { get; private set; }
        /// <summary>How far leaned (-1..1 of a full lean), ducked and jumped (0..1): for drawing.</summary>
        public float LeanAmount { get; private set; }
        public float DuckAmount { get; private set; }
        public float JumpAmount { get; private set; }
        /// <summary>The wrists relative to the shoulders' middle (torso lengths, x = the screen's right, y up), median.</summary>
        public Vector2 SwordWrist { get; private set; }
        public Vector2 ShieldWrist { get; private set; }
        /// <summary>Every move up to this capture time has been reported.</summary>
        public double Settled { get; private set; } = double.NegativeInfinity;
        public float Torso => _torso;
        /// <summary>Quick moves up of the sword hand (raising it for a chop), dropped.</summary>
        public int Raises { get; private set; }
        public int Cleaves { get; private set; }
        /// <summary>The sword brought back after a cut; both arms lowered together (after the super's pose): dropped.</summary>
        public int Returns { get; private set; }
        public int Lowered { get; private set; }
        /// <summary>Moves of the sword hand too slow to be cuts.</summary>
        public int Slow { get; private set; }

        double _lastCut = double.NegativeInfinity;
        Vector2 _lastDirection;
        float _lastSpeed;

        public void Reset()
        {
            _swings.Reset();
            _count = 0;
            _based = false;
            _highRun = _frontRun = _upRun = 0;
            _hands.Clear();
            _lastCut = double.NegativeInfinity;
            Pose = default;
            LeanAmount = DuckAmount = JumpAmount = 0f;
            Settled = double.NegativeInfinity;
            _lastAt = double.NegativeInfinity;
        }

        /// <summary>Where the player stands now is the middle (a duel's start).</summary>
        public void Recenter() => _based = false;

        /// <summary>
        /// One camera sample (once per sample, its capture time): the joints as the camera saw them (raw, mirrored view
        /// space: x = the screen's right, y up), their visibility. Cuts seen go to <paramref name="cuts"/>; <see cref="Pose"/>
        /// is the pose of the sample a step back (the median).
        /// </summary>
        public void Update(double time, Vector3[] raw, float[] visibility, List<SwordCut> cuts)
        {
            if (_count > 0 && time <= _t[_count - 1]) return;
            // the cuts first, on the raw samples (the swing detector keeps its own median)
            Vector2 rs = raw[(int)Joint.RightShoulder], ls = raw[(int)Joint.LeftShoulder];
            Vector2 rh = raw[(int)Joint.RightHip], lh = raw[(int)Joint.LeftHip];
            // the torso as the poses measure it (smoothed); the first samples, as this one shows it
            float torso = _torso > 0f ? _torso : Vector2.Distance((rs + ls) * 0.5f, (rh + lh) * 0.5f);
            var swing = default(SwingEvent);
            bool cut = false;
            if (torso > 1e-4f)
                cut = _swings.Update(time, (rs + ls) * 0.5f, torso, raw[(int)Joint.LeftWrist], visibility[(int)Joint.LeftWrist],
                                     raw[(int)Joint.RightWrist], visibility[(int)Joint.RightWrist], out swing);

            if (_count == 3)
            {
                for (int k = 0; k < 2; k++)
                {
                    _t[k] = _t[k + 1];
                    foreach (var j in Used)
                    {
                        int i = (int)j;
                        _p[k, i] = _p[k + 1, i];
                        _v[k, i] = _v[k + 1, i];
                    }
                }
                _count = 2;
            }
            _t[_count] = time;
            foreach (var j in Used)
            {
                int i = (int)j;
                _p[_count, i] = raw[i];
                _v[_count, i] = visibility[i];
            }
            _count++;
            if (_count < 3)
            {
                if (cut) Classify(swing, cuts);
                return;
            }
            double at = _t[1];
            bool gap = _t[2] - _t[1] > 0.25 || _t[1] - _t[0] > 0.25;
            foreach (var j in Used)
            {
                int i = (int)j;
                if (gap)
                {
                    _mp[i] = _p[1, i];
                    _mv[i] = _v[1, i];
                    continue;
                }
                _mp[i] = Mid3(_p[0, i], _p[1, i], _p[2, i]);
                _mv[i] = Mathf.Min(_v[1, i], Mathf.Max(_v[0, i], _v[2, i]));
            }
            Sample(at);
            if (cut) Classify(swing, cuts);
            Settled = Math.Min(at, _swings.PendingSince);
        }

        /// <summary>A swing of the sword hand as a cut: down = a chop (two-handed when the other hand came down beside it),
        /// across = a slash, up = raising the sword (none).</summary>
        void Classify(SwingEvent s, List<SwordCut> cuts)
        {
            var d = s.Direction;
            if (s.Speed < CutSpeed)
            {
                Slow++;
                return;
            }
            if (d.y >= RaiseShare)
            {
                Raises++;
                return;
            }
            // bringing the sword back after a cut: the other way, slower
            if (s.Time - _lastCut < BackSeconds && Vector2.Dot(d, _lastDirection) < -0.4f && s.Speed < BackSpeedShare * _lastSpeed)
            {
                Returns++;
                return;
            }
            Cut kind = d.y <= -ChopShare ? Cut.Chop : Cut.Slash;
            if (kind == Cut.Chop && OtherHandDown(s.Time, out bool together))
            {
                if (!together)
                {
                    // both arms coming down apart: lowering them (after the super's pose), no cut
                    Lowered++;
                    return;
                }
                kind = Cut.Cleave;
                Cleaves++;
            }
            _lastCut = s.Time;
            _lastDirection = d;
            _lastSpeed = s.Speed;
            cuts?.Add(new SwordCut { Time = s.Time, Cut = kind, Direction = d, Speed = s.Speed, From = d.x > 0f ? -1 : 1 });
        }

        /// <summary>The shield hand went down too over the last moment (<paramref name="together"/>: beside the sword hand,
        /// both on the hilt).</summary>
        bool OtherHandDown(double time, out bool together)
        {
            together = false;
            if (_hands.Count < 2) return false;
            var now = _hands[_hands.Count - 1];
            float top = float.NegativeInfinity;
            foreach (var h in _hands)
                if (time - h.time <= CleaveWindow + 0.1 && h.time <= time + 0.1) top = Mathf.Max(top, h.shield.y);
            if (top - now.shield.y < CleaveDrop) return false;
            together = Vector2.Distance(now.shield, now.sword) <= CleaveNear;
            return true;
        }

        void Sample(double at)
        {
            Vector2 sl = _mp[(int)Joint.LeftShoulder], sr = _mp[(int)Joint.RightShoulder];
            Vector2 hl = _mp[(int)Joint.LeftHip], hr = _mp[(int)Joint.RightHip];
            var shoulders = (sl + sr) * 0.5f;
            var hips = (hl + hr) * 0.5f;
            bool hipsSeen = _mv[(int)Joint.LeftHip] >= 0.3f && _mv[(int)Joint.RightHip] >= 0.3f;
            bool shouldersSeen = _mv[(int)Joint.LeftShoulder] >= 0.3f && _mv[(int)Joint.RightShoulder] >= 0.3f;
            if (!shouldersSeen) return;
            float dt = double.IsNegativeInfinity(_lastAt) ? 0f : (float)Math.Min(0.25, at - _lastAt);
            _lastAt = at;
            float measured = hipsSeen ? Vector2.Distance(shoulders, hips) : Vector2.Distance(sl, sr) * 1.9f;
            if (_torso <= 0f) _torso = measured;
            else if (hipsSeen) _torso += (measured - _torso) * Mathf.Min(1f, dt * 2f);
            float T = Mathf.Max(_torso, 1e-4f);
            if (!_based)
            {
                _baseX = shoulders.x;
                _baseY = shoulders.y;
                _baseHipsY = hips.y;
                _based = true;
            }

            // leaning: over the hips, or away from where the player stands
            float tilt = hipsSeen ? (shoulders.x - hips.x) / T : 0f;
            float shift = (shoulders.x - _baseX) / T;
            float lean = Mathf.Abs(tilt) / TiltOn >= Mathf.Abs(shift) / ShiftOn ? tilt / TiltOn : shift / ShiftOn;
            int side = Pose.Lean;
            if (side == 0)
            {
                if (Mathf.Abs(tilt) >= TiltOn || Mathf.Abs(shift) >= ShiftOn) side = lean > 0f ? 1 : -1;
            }
            else if (Mathf.Sign(tilt) != side && Mathf.Sign(shift) != side || Mathf.Abs(tilt) < TiltOff && Mathf.Abs(shift) < ShiftOff)
                side = 0;
            LeanAmount = Mathf.Clamp(lean, -1.5f, 1.5f) / 1.5f;

            // ducking: the shoulders lower than where they stand; jumping: the shoulders and the hips higher
            float drop = (_baseY - shoulders.y) / T;
            float lift = -drop;
            float hipsLift = hipsSeen ? (hips.y - _baseHipsY) / T : lift;
            bool duck = Pose.Duck ? drop >= DuckOff : drop >= DuckOn;
            bool jump = Pose.Jump ? lift >= JumpOff : lift >= JumpOn && hipsLift >= JumpHips;
            DuckAmount = Mathf.Clamp01(drop / (DuckOn * 1.6f));
            JumpAmount = Mathf.Clamp01(lift / (JumpOn * 1.8f));

            // where the player stands follows them, slowly while they lean, duck or jump
            float rate = side == 0 && !duck && !jump ? Follow : FollowAway;
            float k = Mathf.Min(1f, dt * rate);
            _baseX += (shoulders.x - _baseX) * k;
            bool still = !duck && !jump && drop < DuckOff && lift < JumpOff;
            float ky = still ? k : Mathf.Min(1f, dt * FollowAway * 0.3f);
            _baseY += (shoulders.y - _baseY) * ky;
            if (hipsSeen) _baseHipsY += (hips.y - _baseHipsY) * ky;

            // the hands: the shield's place, both arms up
            var lw = ((Vector2)_mp[(int)Joint.LeftWrist] - shoulders) / T;
            var rw = ((Vector2)_mp[(int)Joint.RightWrist] - shoulders) / T;
            var shield = _rightHanded ? lw : rw;
            var sword = _rightHanded ? rw : lw;
            SwordWrist = sword;
            ShieldWrist = shield;
            _hands.Add((at, shield, sword));
            while (_hands.Count > 0 && at - _hands[0].time > 0.6) _hands.RemoveAt(0);
            bool shieldSeen = _mv[(int)(_rightHanded ? Joint.LeftWrist : Joint.RightWrist)] >= PoseVisibility;
            bool both = shieldSeen && _mv[(int)(_rightHanded ? Joint.RightWrist : Joint.LeftWrist)] >= PoseVisibility;
            bool high = shieldSeen && shield.y >= ShieldHigh && Mathf.Abs(shield.x) <= 1.2f;
            bool front = shieldSeen && !high && shield.y >= ShieldLow && Mathf.Abs(shield.x) <= ShieldAcross;
            bool up = both && lw.y >= ArmsUpAbove && rw.y >= ArmsUpAbove;
            _highRun = high ? _highRun + 1 : 0;
            _frontRun = front ? _frontRun + 1 : 0;
            _upRun = up ? _upRun + 1 : 0;
            var guard = _highRun >= PoseSamples ? Guard.High : _frontRun >= PoseSamples ? Guard.Front : Guard.Open;

            Pose = new DuelPose
            {
                Shield = guard,
                Lean = side,
                Duck = duck,
                Jump = jump,
                ArmsUp = _upRun >= PoseSamples + 1,
                // where the head is against where the player stands, in the duel's metres (a torso length is half a
                // metre: the same move counts the same for a child and an adult)
                HeadX = shift * MetresPerTorso,
                HeadDrop = Mathf.Max(0f, drop) * MetresPerTorso,
                Lift = jump ? Mathf.Max(0f, lift) * MetresPerTorso : 0f,
            };
        }

        static Vector3 Mid3(Vector3 a, Vector3 b, Vector3 c) => new Vector3(Mid(a.x, b.x, c.x), Mid(a.y, b.y, c.y), Mid(a.z, b.z, c.z));
        static float Mid(float a, float b, float c) => Mathf.Max(Mathf.Min(a, b), Mathf.Min(Mathf.Max(a, b), c));
    }
}
