using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using MoveIt.Motion;
using UnityEngine;
using Joint = MoveIt.Motion.Joint;

namespace MoveIt.Games.Iks.Tests
{
    /// <summary>
    /// A camera with simulated people before it (<see cref="IksPilot"/>), as the box has one: 30 pictures a second (drawn here, sent as the camera's stream), each reaching the game 45 ms after it was
    /// taken and its poses 75 ms after, with the pose model's jitter and a jump now and then. They stand still, raise both hands to begin, then play the page they see on the screen.
    /// </summary>
    public sealed class TestCamera : MonoBehaviour
    {
        public int Port, Video;
        public IksGame Game;
        public readonly List<IksPilot> Who = new List<IksPilot>();
        public Vector2[] Floor;
        public float[] Unit;
        /// <summary>One person's poses in each packet, by turns, as the box shares its AI.</summary>
        public bool Alternate;
        /// <summary>The legs are behind a table: the model isn't sure of them.</summary>
        public bool Table;
        public float Jitter = 0.008f;
        /// <summary>Who has walked out of the picture (-1 nobody).</summary>
        public int Gone = -1;
        /// <summary>They stand there and don't raise their hands (-1 nobody).</summary>
        public int Shy = -1;
        /// <summary>Where each really was, by the picture's time (seconds).</summary>
        public readonly List<(double at, Vector2[][] joints)> Truth = new List<(double, Vector2[][])>();

        const int W = 320, H = 240;
        const float Aspect = 4f / 3f;
        readonly UdpClient _udp = new UdpClient();
        readonly Queue<(double due, byte[] data, int port)> _out = new Queue<(double, byte[], int)>(), _outPoses = new Queue<(double, byte[], int)>();
        readonly System.Random _r = new System.Random(5);
        readonly Figure _f = new Figure();
        readonly List<Capsule> _caps = new List<Capsule>();
        Texture2D _picture;
        readonly Color32[] _px = new Color32[W * H];
        Color32[] _room;
        double _next;
        float _up;
        long _frame;
        IksRun.Stage _was;

        static double Clock => (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;

        void OnDestroy()
        {
            _udp.Close();
            if (_picture != null) Destroy(_picture);
        }

        void Update()
        {
            double now = Clock;
            if (_next == 0) _next = now;
            int guard = 0;
            while (now >= _next && guard++ < 3) { Take(_next, 1f / 30f); _next += 1.0 / 30; }
            if (now - _next > 0.3) _next = now;
            while (_out.Count > 0 && _out.Peek().due <= now) Send(_out.Dequeue());
            while (_outPoses.Count > 0 && _outPoses.Peek().due <= now) Send(_outPoses.Dequeue());
        }

        void Send((double due, byte[] data, int port) d) => _udp.Send(d.data, d.data.Length, new IPEndPoint(IPAddress.Loopback, d.port));

        float Noise() => (float)(_r.NextDouble() + _r.NextDouble() + _r.NextDouble() - 1.5) * 1.15f;

        void Take(double at, float dt)
        {
            var run = Game.Run;
            bool playing = Game.Now == IksGame.State.Playing && run != null;
            var stage = playing ? run.Now : IksRun.Stage.Ready;
            _up = playing ? 0f : _up + dt;
            var truth = new Vector2[Who.Count][];
            var people = new List<PersonPacket>();
            if (_room == null) Room();
            Array.Copy(_room, _px, _px.Length);
            for (int k = 0; k < Who.Count; k++)
            {
                var p = Who[k];
                if (playing && run.Number > 0 && stage == IksRun.Stage.Ready && _was != IksRun.Stage.Ready) Floor[k].x += p.Settle() * Unit[k];
                if (playing) { if (!Game.Paused) p.Step(run.Page, k, run.At, stage is IksRun.Stage.Shown or IksRun.Stage.Ready, dt); }
                else
                {
                    var to = Stance.Rest;
                    to.X = p.Now.X;
                    if (k != Shy && (_up > 2.6f && _up < 4.2f || _up > 6f && _up < 7.4f || _up > 10f && _up < 11.4f)) to.ArmL = to.ArmR = 172f;
                    p.Now = Stance.Lerp(p.Now, to, 1f - Mathf.Exp(-dt / 0.12f));
                }
                p.Now.Place(p.Build, Floor[k], Unit[k], _f);
                truth[k] = (Vector2[])_f.J.Clone();
                if (Gone == k) continue;
                Draw(k);
                if (Alternate && _frame % Who.Count != k) continue;
                var one = new PersonPacket { id = k, tid = k + 1, score = 0.95f, k = new float[17 * 4], wk = new float[0] };
                for (int j = 0; j < 17; j++)
                {
                    float jump = _r.NextDouble() < 0.0008 ? 0.35f * Unit[k] : 0f;     // (a glitch: a joint somewhere else in one picture)
                    var q = _f.J[j] + new Vector2(Noise(), Noise()) * (Jitter * Unit[k]) + new Vector2(jump, -jump);
                    bool leg = j is (int)Joint.LeftKnee or (int)Joint.RightKnee or (int)Joint.LeftAnkle or (int)Joint.RightAnkle;
                    one.k[j * 4] = 1f - q.x / Aspect;
                    one.k[j * 4 + 1] = 1f - q.y;
                    one.k[j * 4 + 3] = Table && leg || q.y < 0f || q.y > 1f || q.x < 0f || q.x > Aspect ? 0.15f : 0.95f;
                }
                people.Add(one);
            }
            _was = stage;
            Truth.Add((at, truth));
            long ms = (long)Math.Round(at * 1000.0);
            var packet = new MotionPacket { v = 1, src = "test", t = ms, f = ++_frame, w = 1024, h = 768, fps = 30f, inf = 20f, cam = 30f, model = "test", people = people.ToArray() };
            _outPoses.Enqueue((at + 0.075, Encoding.UTF8.GetBytes(JsonUtility.ToJson(packet)), Port));

            if (_picture == null) _picture = new Texture2D(W, H, TextureFormat.RGB24, false);
            _picture.SetPixels32(_px);
            _picture.Apply(false);
            byte[] jpg = _picture.EncodeToJPG(80), data = new byte[20 + jpg.Length];
            data[0] = (byte)'T'; data[1] = (byte)'V'; data[2] = (byte)'F'; data[3] = (byte)'1';
            BitConverter.GetBytes(ms).CopyTo(data, 4);
            BitConverter.GetBytes(W).CopyTo(data, 12);
            BitConverter.GetBytes(H).CopyTo(data, 16);
            jpg.CopyTo(data, 20);
            _out.Enqueue((at + 0.045, data, Video));
        }

        /// <summary>The body into the picture (the camera's: not mirrored; rows from the bottom).</summary>
        void Draw(int k)
        {
            _f.Capsules(_caps);
            // legs first, then the trunk, the arms, the head
            int Order(Part p) => p is Part.ThighL or Part.ThighR or Part.ShinL or Part.ShinR ? 0 : p == Part.Torso ? 1 : p == Part.Head ? 3 : 2;
            var shirt = k == 0 ? new Color32(66, 104, 168, 255) : new Color32(188, 120, 60, 255);
            var skin = new Color32(214, 164, 134, 255);
            for (int pass = 0; pass < 4; pass++)
                foreach (var c in _caps)
                {
                    if (Order(c.Part) != pass) continue;
                    Color32 col = c.Part switch { Part.Head or Part.ForearmL or Part.ForearmR => skin, Part.Torso or Part.UpperArmL or Part.UpperArmR => shirt, _ => new Color32(58, 58, 72, 255) };
                    Vector2 a = new Vector2(W - c.A.x / Aspect * W, c.A.y * H), b = new Vector2(W - c.B.x / Aspect * W, c.B.y * H);
                    float r = c.R * H * (c.Part == Part.Head ? 0.80f : 0.95f);
                    int x0 = Mathf.Max(0, (int)(Mathf.Min(a.x, b.x) - r)), x1 = Mathf.Min(W - 1, (int)(Mathf.Max(a.x, b.x) + r) + 1), y0 = Mathf.Max(0, (int)(Mathf.Min(a.y, b.y) - r)), y1 = Mathf.Min(H - 1, (int)(Mathf.Max(a.y, b.y) + r) + 1);
                    Vector2 d = b - a;
                    float l = Mathf.Max(1e-4f, d.sqrMagnitude);
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            var q = new Vector2(x + 0.5f, y + 0.5f) - a;
                            float t = Mathf.Clamp01(Vector2.Dot(q, d) / l);
                            float e = (q - d * t).sqrMagnitude;
                            if (e > r * r) continue;
                            float s = 1.12f - 0.35f * e / (r * r);
                            _px[y * W + x] = new Color32((byte)Mathf.Min(255, col.r * s), (byte)Mathf.Min(255, col.g * s), (byte)Mathf.Min(255, col.b * s), 255);
                        }
                }
        }

        void Room()
        {
            _room = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float g = 0.82f + 0.18f * y / H - 0.12f * Mathf.Abs(x - W * 0.6f) / W;
                    Color c = y < 34 ? new Color(0.45f, 0.34f, 0.26f) : new Color(0.72f, 0.68f, 0.60f);
                    if (x > 18 && x < 118 && y > 22 && y < 84) c = new Color(0.36f, 0.42f, 0.40f);              // a sofa
                    if (x > 236 && x < 296 && y > 120 && y < 196) c = new Color(0.55f, 0.66f, 0.76f);          // a window
                    c *= g * (0.985f + 0.03f * (float)_r.NextDouble());
                    c.a = 1f;
                    _room[y * W + x] = c;
                }
        }
    }
}
