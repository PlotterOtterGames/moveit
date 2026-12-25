using System;
using UnityEngine;

namespace MoveIt.Games.Arcade
{
    /// <summary>A place on the ride: where the car is, which way is right, up, ahead for it.</summary>
    public readonly struct RideFrame
    {
        public readonly Vector3 At, Right, Up, Ahead;
        public RideFrame(Vector3 at, Vector3 right, Vector3 up, Vector3 ahead) { At = at; Right = right; Up = up; Ahead = ahead; }
        /// <summary>A place in the car's own axes (x right, y up, z ahead) in the world.</summary>
        public Vector3 Place(Vector3 own) => At + Right * own.x + Up * own.y + Ahead * own.z;
        public Vector3 Way(Vector3 own) => Right * own.x + Up * own.y + Ahead * own.z;
    }

    /// <summary>What a camera sees from: its place, what it looks at, which way is up in the picture.</summary>
    public readonly struct RideView
    {
        public readonly Vector3 Eye, Look, Up;
        public RideView(Vector3 eye, Vector3 look, Vector3 up) { Eye = eye; Look = look; Up = up; }
    }

    /// <summary>
    /// The way the car goes (art/ride/track.py, kept in ride_world.bytes): a closed round of about 790 m from the station up the lift, down toward the sea, through the long tent and the
    /// water, over the loop and home. No engine objects: the rules, their tests and the drawing read the same.
    /// </summary>
    public sealed class RideTrack
    {
        const int Row = 10;
        readonly float[] _d;
        public readonly int Count;
        public readonly float Step, Length;
        /// <summary>The highest place; where the car waits; where the ride's camera takes the picture (m along).</summary>
        public readonly float Top, Stand, Shot;
        /// <summary>Behind what is read here in the file: the light's way, where the wheel and the carousel are, the stretches.</summary>
        public readonly int Next;

        public RideTrack(byte[] file)
        {
            if (file == null || file.Length < 64 || file[0] != 'R' || file[1] != 'I' || file[2] != 'D' || file[3] != 'E') throw new ArgumentException("not ride_world.bytes");
            int at = 8;
            Count = BitConverter.ToInt32(file, at);
            Step = BitConverter.ToSingle(file, at + 4);
            Top = BitConverter.ToSingle(file, at + 8);
            Stand = BitConverter.ToSingle(file, at + 12);
            Shot = BitConverter.ToSingle(file, at + 16);
            at += 20;
            Length = Count * Step;
            _d = new float[Count * Row];
            Buffer.BlockCopy(file, at, _d, 0, _d.Length * 4);
            Next = at + _d.Length * 4;
        }

        public float Wrap(float s) { s %= Length; return s < 0f ? s + Length : s; }

        void Between(float s, out int a, out int b, out float t)
        {
            float f = Wrap(s) / Step;
            a = Mathf.Min((int)f, Count - 1);
            t = f - a;
            b = (a + 1) % Count;
            a *= Row; b *= Row;
        }

        Vector3 V(int a, int b, float t, int k) => new Vector3(_d[a + k] + (_d[b + k] - _d[a + k]) * t, _d[a + k + 1] + (_d[b + k + 1] - _d[a + k + 1]) * t, _d[a + k + 2] + (_d[b + k + 2] - _d[a + k + 2]) * t);

        public Vector3 Place(float s) { Between(s, out int a, out int b, out float t); return V(a, b, t, 0); }
        public Vector3 Up(float s) { Between(s, out int a, out int b, out float t); return V(a, b, t, 6).normalized; }

        public RideFrame At(float s)
        {
            Between(s, out int a, out int b, out float t);
            var right = V(a, b, t, 3).normalized;
            var up = V(a, b, t, 6);
            up = (up - right * Vector3.Dot(up, right)).normalized;
            return new RideFrame(V(a, b, t, 0), right, up, Vector3.Cross(right, up));
        }

        /// <summary>How fast the car is there by itself (m/s; a ride's own pace is on top).</summary>
        public float Speed(float s) { Between(s, out int a, out int b, out float t); return _d[a + 9] + (_d[b + 9] - _d[a + 9]) * t; }

        /// <summary>How much the way bends there: aside (+ right) and up, 1/m.</summary>
        public Vector2 Bend(float s)
        {
            var f = At(s);
            var d = (At(s + 1.5f).Ahead - At(s - 1.5f).Ahead) / 3f;
            return new Vector2(Vector3.Dot(d, f.Right), Vector3.Dot(d, f.Up));
        }

        /// <summary>The camera behind the car (track.py Track.view: the world was made for exactly this one). It looks ahead, but never so far off that the two in the car leave their place in the
        /// lower half (the loop, the foot of a climb); it leans into a bend a third as much as the car.</summary>
        public RideView View(float s, float behind = 4.15f, float over = 2.62f, float ahead = 7f, float high = 1.55f)
        {
            var f = At(s);
            var c = f.Up;
            float k = 1f - 0.45f * Mathf.Clamp01((c.y - 0.35f) / 0.45f);
            Vector3 Mix(Vector3 a, float much) => (a * much + Vector3.up * (1f - much)).normalized;
            var eye = Place(s - behind) + Mix(Up(s - behind), k) * over;
            Vector3 far = (Place(s + ahead) + Mix(Up(s + ahead), k) * high - eye).normalized, near = (f.At + c * 1.25f - f.Ahead * 0.42f - eye).normalized;
            float r = Mathf.Acos(Mathf.Clamp(Vector3.Dot(far, near), -1f, 1f)), a = r * Mathf.Rad2Deg;
            if (a > 0.01f)
            {
                float b = (a - 2f * Mathf.Log(1f + Mathf.Exp((a - 16.5f) / 2f))) / a;
                far = ((near * Mathf.Sin((1f - b) * r) + far * Mathf.Sin(b * r)) / Mathf.Sin(r)).normalized;
            }
            return new RideView(eye, eye + far * 10f, Mix(c, 1f - 0.66f * Mathf.Clamp01((c.y - 0.05f) / 0.45f)));
        }

        /// <summary>The title's camera (track.py title): before the waiting car on the hill's side, the big wheel and the sea behind it; k 0..1: it drifts a little.</summary>
        public RideView Title(float k)
        {
            var f = At(Stand);
            var flat = new Vector3(f.Right.x, 0f, f.Right.z).normalized;
            return new RideView(f.At + f.Ahead * (6f + 0.5f * k) - flat * (4.2f * (1f - 0.10f * k)) + Vector3.up * (2.4f + 0.25f * k), f.At + f.Ahead * 0.99f + flat * 0.62f + Vector3.up * 1.58f, Vector3.up);
        }

        /// <summary>The camera that takes the picture of the ride (world.py photo).</summary>
        public RideView Photo(float s)
        {
            var f = At(s);
            return new RideView(f.At + f.Ahead * 4.4f + f.Right * 0.9f + f.Up * 1.45f, f.At + f.Up * 1.30f - f.Right * 0.05f, (f.Up * 0.55f + Vector3.up * 0.45f).normalized);
        }
    }
}
