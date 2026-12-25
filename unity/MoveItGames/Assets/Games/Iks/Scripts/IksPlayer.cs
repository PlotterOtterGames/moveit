using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Iks
{
    /// <summary>One player as the camera sees them: where they were at any moment (<see cref="PoseTrack"/>), how they are built, where they stand, and what of them is seen.</summary>
    public sealed class IksPlayer
    {
        public readonly int Index;
        public readonly PoseTrack Track = new PoseTrack();
        public Build Build = new Build();
        /// <summary>The body in the picture on the screen now.</summary>
        public readonly Figure Live = new Figure();
        public bool Seen;
        public Body Body;
        public Move Last;

        // where there is no camera: a simulated body, or the keys'
        public IksPilot Pilot;
        public Stance Way = Stance.Rest;
        public Vector2 Floor;
        public float Unit;

        readonly float[] _seen = new float[Skeleton.JointCount];
        readonly float[] _hips = new float[30], _sorted = new float[30], _xs = new float[7], _sortedX = new float[7];
        int _n, _nx;
        double _last, _hipAt;

        public IksPlayer(int index) => Index = index;

        public void Reset()
        {
            Track.Clear();
            Build = new Build();
            Last = Move.None;
            _n = _nx = 0;
            _last = _hipAt = 0;
            Unit = 0f;
            Seen = false;
            for (int i = 0; i < _seen.Length; i++) _seen[i] = 0f;
        }

        /// <summary>A new sample of the camera's AI.</summary>
        public void Sample(Body body)
        {
            if (body.SampleTime == _last) return;
            float dt = _last > 0 ? Mathf.Clamp((float)(body.SampleTime - _last), 0f, 0.2f) : 0.03f;
            _last = body.SampleTime;
            Track.Add(body.SampleTime, body.Raw, body.Visibility);
            for (int i = 0; i < _seen.Length; i++)
            {
                bool on = body.Visibility[i] >= 0.5f && body.Raw[i].y > -0.01f;     // (under the picture's edge the model only guesses)
                _seen[i] = Mathf.Lerp(_seen[i], on ? 1f : 0f, 1f - Mathf.Exp(-dt / 0.6f));
            }
            float u = body.TorsoLength;
            Unit = Unit <= 0f ? u : Mathf.Lerp(Unit, u, 1f - Mathf.Exp(-dt / 0.8f));
            float x = body.HipCenter.x, y = body.HipCenter.y;
            _xs[_nx++ % _xs.Length] = x;
            if (body.SampleTime - _hipAt < 0.2) return;
            _hipAt = body.SampleTime;
            _hips[_n++ % _hips.Length] = y;      // (six seconds of them)
        }

        /// <summary>The body in the picture taken at a moment (camera seconds; 0: there is no picture, as it is drawn now).</summary>
        public bool See(double when, Figure to)
        {
            if (when > 0 && Track.At(when, to)) return true;
            if (Body == null || !Body.IsTracking) return false;
            for (int i = 0; i < to.J.Length; i++)
            {
                to.J[i] = Body.Shown[i];
                to.Sure[i] = Body.Visibility[i] >= PoseTrack.SureFrom;
            }
            to.Unit = Unit;
            return to.Whole;
        }

        public bool SeesKnees => Mathf.Max(_seen[(int)Joint.LeftKnee], _seen[(int)Joint.RightKnee]) > 0.6f;
        public bool SeesAnkles => SeesKnees && Mathf.Min(_seen[(int)Joint.LeftAnkle], _seen[(int)Joint.RightAnkle]) > 0.6f;

        /// <summary>How high the hips are as one stands (a squat or a jump doesn't count): near the top of the last seconds' heights.</summary>
        float RestHips(float now)
        {
            int n = Mathf.Min(_n, _hips.Length);
            if (n < 3) return now;
            System.Array.Copy(_hips, _sorted, n);
            System.Array.Sort(_sorted, 0, n);
            return _sorted[(int)((n - 1) * 0.7f)];
        }

        float RestX(float now)
        {
            int n = Mathf.Min(_nx, _xs.Length);
            if (n < 3) return now;
            System.Array.Copy(_xs, _sortedX, n);
            System.Array.Sort(_sortedX, 0, n);
            return _sortedX[n / 2];
        }

        /// <summary>The lowest the paint may go (view space): what the camera sees of them.</summary>
        float LowOf(Vector2 hips, float u)
        {
            if (Pilot != null || SeesAnkles) return -1f;
            if (SeesKnees && Body != null) return Mathf.Min(Body.Joints[(int)Joint.LeftKnee].y, Body.Joints[(int)Joint.RightKnee].y) - 0.30f * u;
            return hips.y - 0.30f * u;
        }

        /// <summary>What the next page is made for: a copy, the page is made beside the game.</summary>
        public Stander Stand(Rect room)
        {
            var s = new Stander { Build = Build.Copy(), Last = Last };
            if (Pilot != null || Body == null)
            {
                s.Unit = Unit;
                s.Floor = Floor;
                s.Field = new Field { Room = room, Low = room.yMin, Knees = true, Ankles = true };
                Way.Place(Build, Floor, Unit, s.Now);
                return s;
            }
            Vector2 hips = Body.HipCenter;
            float u = Mathf.Max(0.02f, Unit), rest = RestHips(hips.y);
            s.Unit = u;
            s.Floor = new Vector2(RestX(hips.x), rest - (Build.Thigh + Build.Shin) * u * 0.996f);
            s.Now.CopyFrom(Live);
            if (!Live.Whole) See(0, s.Now);
            s.Field = new Field { Room = room, Low = Mathf.Max(room.yMin, LowOf(new Vector2(hips.x, rest), u)), Knees = SeesKnees, Ankles = SeesAnkles };
            return s;
        }

        /// <summary>The part of the picture to show of them: from the lowest seen (or a little under the hips) to well over the head.</summary>
        public bool Frame(out Vector2 low, out Vector2 high)
        {
            low = high = default;
            if (Body == null || !Body.IsTracking || !Body.ShouldersVisible || Unit <= 0.01f) return false;
            Vector2 hips = Body.HipCenter;
            float u = Unit, y = RestHips(hips.y);
            float bottom = SeesAnkles ? y - (Build.Thigh + Build.Shin + 0.22f) * u : SeesKnees ? y - (Build.Thigh + 0.35f) * u : y - 0.5f * u;
            low = new Vector2(hips.x, bottom);
            high = new Vector2(hips.x, y + 2.6f * u);
            return true;
        }
    }
}
