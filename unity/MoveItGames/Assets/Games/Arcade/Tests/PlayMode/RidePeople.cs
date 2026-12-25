using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Arcade.Tests
{
    /// <summary>Simulated people before a camera as the box has one: 30 pictures a second, their poses in the game 75 ms after, with the pose model's jitter and a jump now and then; two people by
    /// turns. They raise both hands to begin, then do what they see coming on the ride (<see cref="RidePilot"/>).</summary>
    public sealed class RidePeople : MonoBehaviour
    {
        public int Port;
        public RideGame Game;
        public readonly List<RidePilot> Who = new List<RidePilot>();
        /// <summary>Who has walked out of the picture (-1 nobody).</summary>
        public int Gone = -1;
        /// <summary>They stand there and don't raise their hands.</summary>
        public bool Shy;
        public float Unit = 0.19f, Jitter = 0.012f, Delay = 0.075f;

        const float Aspect = 4f / 3f;
        readonly UdpClient _udp = new UdpClient();
        readonly Queue<(double due, byte[] data)> _out = new Queue<(double, byte[])>();
        readonly System.Random _r = new System.Random(5);
        double _next;
        float _up;
        long _frame;

        static double Clock => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;
        void OnDestroy() => _udp.Close();

        void Update()
        {
            double now = Clock;
            if (_next == 0) _next = now;
            int guard = 0;
            while (now >= _next && guard++ < 3) { Take(_next, 1f / 30f); _next += 1.0 / 30; }
            if (now - _next > 0.3) _next = now;
            while (_out.Count > 0 && _out.Peek().due <= now) { var d = _out.Dequeue(); _udp.Send(d.data, d.data.Length, new IPEndPoint(IPAddress.Loopback, Port)); }
        }

        float Noise() => (float)(_r.NextDouble() + _r.NextDouble() + _r.NextDouble() - 1.5) * 1.15f;

        void Take(double at, float dt)
        {
            bool rides = Game.Current == RideGame.Phase.Riding;
            _up = rides || Shy ? 0f : _up + dt;
            var people = new List<PersonPacket>();
            for (int k = 0; k < Who.Count; k++)
            {
                RidePose p;
                if (rides) p = Who[k].Step(Game.Run, k, Game.Paused ? 0f : dt);
                else
                {
                    bool up = _up > 2.6f && _up < 4.4f || _up > 6f && _up < 7.6f || _up > 10f && _up < 11.6f;
                    p = new RidePose { HandL = up ? new Vector2(-0.40f, 1.0f) : new Vector2(-0.46f, -0.66f), HandR = up ? new Vector2(0.40f, 1.0f) : new Vector2(0.46f, -0.66f), ElbowL = up ? new Vector2(-0.48f, 0.45f) : new Vector2(-0.47f, -0.36f), ElbowR = up ? new Vector2(0.48f, 0.45f) : new Vector2(0.47f, -0.36f) };
                }
                if (Gone == k || Who.Count > 1 && _frame % Who.Count != k) continue;
                var s = new Vector2(Who.Count == 1 ? Aspect * 0.5f : Aspect * (k == 0 ? 0.29f : 0.71f), 0.64f - p.Down * Unit);
                var hips = new Vector2(s.x, s.y - Unit * (1f - 0.35f * p.Down));
                Vector2 At(float x, float y) => s + new Vector2(x, y) * Unit;
                var j = new Vector2[17];
                j[(int)Joint.Nose] = At(0f, 0.47f);
                for (int side = -1; side <= 1; side += 2)
                {
                    int o = side < 0 ? 0 : 1;
                    j[(int)Joint.LeftEye + o] = At(side * 0.07f, 0.54f);
                    j[(int)Joint.LeftEar + o] = At(side * 0.15f, 0.50f);
                    j[(int)Joint.LeftShoulder + o] = At(side * 0.37f, 0f);
                    j[(int)Joint.LeftElbow + o] = s + p.Elbow(side) * Unit;
                    j[(int)Joint.LeftWrist + o] = s + p.Hand(side) * Unit;
                    j[(int)Joint.LeftHip + o] = hips + new Vector2(side * 0.22f, 0f) * Unit;
                    j[(int)Joint.LeftKnee + o] = new Vector2(s.x + side * 0.25f * Unit, 0.64f - 1.8f * Unit);
                    j[(int)Joint.LeftAnkle + o] = new Vector2(s.x + side * 0.25f * Unit, 0.64f - 2.6f * Unit);
                }
                var one = new PersonPacket { id = k, tid = k + 1, score = 0.95f, k = new float[17 * 4], wk = new float[0] };
                for (int i = 0; i < 17; i++)
                {
                    float jump = _r.NextDouble() < 0.0008 ? 0.35f * Unit : 0f;
                    var q = j[i] + new Vector2(Noise(), Noise()) * (Jitter * Unit) + new Vector2(jump, -jump);
                    one.k[i * 4] = 1f - q.x / Aspect;
                    one.k[i * 4 + 1] = 1f - q.y;
                    one.k[i * 4 + 3] = q.y < 0f || q.y > 1f || q.x < 0f || q.x > Aspect ? 0.15f : 0.95f;
                }
                people.Add(one);
            }
            var packet = new MotionPacket { v = 1, src = "test", t = (long)Math.Round(at * 1000.0), f = ++_frame, w = 1024, h = 768, fps = 30f, inf = 20f, cam = 30f, model = "test", people = people.ToArray() };
            _out.Enqueue((at + Delay, Encoding.UTF8.GetBytes(JsonUtility.ToJson(packet))));
        }
    }
}
